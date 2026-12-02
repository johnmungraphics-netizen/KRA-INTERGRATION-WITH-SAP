using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.Models;
using SAPS4HANA.TIMS.Core.settings;
using SAPS4HANA.TIMS.Infrastructure.Services;
using System.Text.Json;

namespace SAPS4HANA.TIMS.API.Controllers
{
    [ApiController]
    [Route("api/configuration")]
    public class ConfigurationController : ControllerBase
    {
        private readonly IOptionsMonitor<DTRSettings> _dtrSettings;
        private readonly IOptions<S4HanaSettings> _s4HanaSettings;
        private readonly ILogger<ConfigurationController> _logger;
        private readonly string _configPath;
        private static readonly object _lockObject = new object();

        private readonly IDocumentService _documentService;

        public ConfigurationController(
            IOptionsMonitor<DTRSettings> dtrSettings,
            IOptions<S4HanaSettings> s4HanaSettings,
            ILogger<ConfigurationController> logger,
            IDocumentService documentService)  // Add this parameter
        {
            _dtrSettings = dtrSettings;
            _s4HanaSettings = s4HanaSettings;
            _logger = logger;
            _documentService = documentService;

            _configPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Leysco TIMS-SAP Integration",
                "appsettings.api.json"
            );
        }

        [HttpGet]
        public ActionResult<object> GetConfiguration()
        {
            try
            {
                _logger.LogInformation("Getting configuration");

                // Read fresh from file
                if (!System.IO.File.Exists(_configPath))
                {
                    _logger.LogError("Configuration file not found at: {path}", _configPath);
                    return StatusCode(500, new { error = "Configuration file not found" });
                }

                var jsonString = System.IO.File.ReadAllText(_configPath);
                var jsonDoc = JsonDocument.Parse(jsonString);
                var root = jsonDoc.RootElement;

                bool fiscalizationEnabled = false;
                if (root.TryGetProperty("DTRSettings", out JsonElement dtrSettings) &&
                    dtrSettings.TryGetProperty("FiscalizationEnabled", out JsonElement fiscalizationEnabledElement))
                {
                    fiscalizationEnabled = fiscalizationEnabledElement.GetBoolean();
                }

                // Read current settings directly from file to ensure latest values
                var currentSettings = JsonSerializer.Deserialize<dynamic>(jsonString);

                // Return merged configuration
                var config = new
                {
                    DTR = new
                    {
                        TicketPath = dtrSettings.GetProperty("TicketPath").GetString(),
                        SentPath = dtrSettings.GetProperty("SentPath").GetString(),
                        FailPath = dtrSettings.GetProperty("FailPath").GetString(),
                        TransactionDbPath = dtrSettings.GetProperty("TransactionDbPath").GetString(),
                        ResponseTimeoutSeconds = dtrSettings.GetProperty("ResponseTimeoutSeconds").GetInt32(),
                        FiscalizationEnabled = fiscalizationEnabled
                    },
                    S4Hana = new
                    {
                        BaseUrl = root.GetProperty("S4Hana").GetProperty("BaseUrl").GetString(),
                        DocumentsEndpoint = root.GetProperty("S4Hana").GetProperty("DocumentsEndpoint").GetString(),
                        Username = root.GetProperty("S4Hana").GetProperty("Username").GetString(),
                        SapClient = root.GetProperty("S4Hana").GetProperty("SapClient").GetString(),
                        FromDate = root.GetProperty("S4Hana").GetProperty("FromDate").GetString(),
                        ToDate = root.GetProperty("S4Hana").GetProperty("ToDate").GetString(),
                        Password = "" // Don't send the actual password
                    }
                };

                _logger.LogInformation("Successfully read configuration from: {path}", _configPath);
                return Ok(config);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting configuration from: {path}", _configPath);
                return StatusCode(500, new { error = $"Failed to get configuration: {ex.Message}" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> UpdateConfiguration([FromBody] ConfigurationUpdateRequest request)
        {
            try
            {
                _logger.LogInformation("Updating configuration");

                // Validate new settings
                ValidateConfiguration(request);

                lock (_lockObject)
                {
                    if (!System.IO.File.Exists(_configPath))
                    {
                        _logger.LogError("Configuration file not found at: {path}", _configPath);
                        return StatusCode(500, new { error = "Configuration file not found" });
                    }

                    var jsonString = System.IO.File.ReadAllText(_configPath);
                    var document = JsonDocument.Parse(jsonString);
                    var root = document.RootElement;

                    _logger.LogInformation("Current config before update: {config}", jsonString);

                    var newConfig = new Dictionary<string, object>();
                    foreach (JsonProperty property in root.EnumerateObject())
                    {
                        if (property.Name == "DTRSettings")
                        {
                            var dtrSettings = new Dictionary<string, object>
                            {
                                { "TicketPath", request.DTR.TicketPath },
                                { "SentPath", request.DTR.SentPath },
                                { "FailPath", request.DTR.FailPath },
                                { "TransactionDbPath", request.DTR.TransactionDbPath },
                                { "ResponseTimeoutSeconds", request.DTR.ResponseTimeoutSeconds },
                                { "FiscalizationEnabled", request.DTR.FiscalizationEnabled }
                            };
                            newConfig[property.Name] = dtrSettings;
                        }
                        else if (property.Name == "S4Hana")
                        {
                            var s4HanaSettings = new
                            {
                                BaseUrl = request.S4Hana.BaseUrl,
                                DocumentsEndpoint = request.S4Hana.DocumentsEndpoint,
                                Username = request.S4Hana.Username,
                                Password = !string.IsNullOrEmpty(request.S4Hana.Password) ?
                                    request.S4Hana.Password : _s4HanaSettings.Value.Password,
                                SapClient = request.S4Hana.SapClient,
                                FromDate = request.S4Hana.FromDate,
                                ToDate = request.S4Hana.ToDate
                            };
                            newConfig[property.Name] = s4HanaSettings;
                        }
                        else
                        {
                            newConfig[property.Name] = JsonSerializer.Deserialize<object>(property.Value.GetRawText());
                        }
                    }

                    var options = new JsonSerializerOptions { WriteIndented = true };
                    var newJsonString = JsonSerializer.Serialize(newConfig, options);

                    _logger.LogInformation("New config to write: {config}", newJsonString);

                    // Ensure directory exists
                    Directory.CreateDirectory(Path.GetDirectoryName(_configPath));

                    // Save configuration
                    System.IO.File.WriteAllText(_configPath, newJsonString);

                    // Verify what was written
                    var verifyConfig = JsonDocument.Parse(System.IO.File.ReadAllText(_configPath));
                    bool actualState = verifyConfig.RootElement
                        .GetProperty("DTRSettings")
                        .GetProperty("FiscalizationEnabled")
                        .GetBoolean();

                    _logger.LogInformation("Verified state after write: {state}", actualState);

                    return Ok(new { message = "Configuration saved successfully" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving configuration");
                return StatusCode(500, new { error = $"Failed to save configuration: {ex.Message}" });
            }
        }







        [HttpGet("doctypes")]
        public async Task<IActionResult> GetDocTypes()
        {
            try
            {
                var result = await _documentService.GetDocumentTypes();
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting document types");
                return StatusCode(500, new { error = "Failed to get document types" });
            }
        }

        [HttpPost("doctypes")]
        public async Task<IActionResult> UpdateDocTypes([FromBody] Core.Models.DocumentTypesRequest request)
        {
            try
            {
                var result = await _documentService.UpdateDocumentTypes(request);  // Changed from DocumentService to _documentService
                return Ok(new { message = "Document types updated successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating document types");
                return StatusCode(500, new { error = "Failed to update document types" });
            }
        }

        // Remove this class from here since it's defined in Core.Models
        // public class DocumentTypesRequest
        // {
        //     public string invoice_type { get; set; }
        //     public string credit_type { get; set; }
        // }

        public class DocumentTypesRequest
        {
            public string invoice_type { get; set; }
            public string credit_type { get; set; }
        }





        private void ValidateConfiguration(ConfigurationUpdateRequest request)
        {
            var dtrSettings = new DTRSettings
            {
                TicketPath = request.DTR.TicketPath,
                SentPath = request.DTR.SentPath,
                FailPath = request.DTR.FailPath,
                TransactionDbPath = request.DTR.TransactionDbPath,
                ResponseTimeoutSeconds = request.DTR.ResponseTimeoutSeconds,
                FiscalizationEnabled = request.DTR.FiscalizationEnabled
            };

            var s4HanaSettings = new S4HanaSettings
            {
                BaseUrl = request.S4Hana.BaseUrl,
                DocumentsEndpoint = request.S4Hana.DocumentsEndpoint,
                Username = request.S4Hana.Username,
                Password = request.S4Hana.Password,
                SapClient = request.S4Hana.SapClient,
                FromDate = request.S4Hana.FromDate,
                ToDate = request.S4Hana.ToDate
            };

            // Assuming Validate method is part of S4HanaSettings class
            s4HanaSettings.Validate();

            // Add validation logic for DTRSettings here
            if (string.IsNullOrEmpty(dtrSettings.TicketPath) ||
                string.IsNullOrEmpty(dtrSettings.SentPath) ||
                string.IsNullOrEmpty(dtrSettings.FailPath) ||
                string.IsNullOrEmpty(dtrSettings.TransactionDbPath) ||
                dtrSettings.ResponseTimeoutSeconds <= 0)
            {
                throw new ArgumentException("Invalid DTR settings");
            }
        }
    }










    public class ConfigurationUpdateRequest
    {
        public DTRConfigUpdate DTR { get; set; }
        public S4HanaConfigUpdate S4Hana { get; set; }
    }

    public class DTRConfigUpdate
    {
        public string TicketPath { get; set; }
        public string SentPath { get; set; }
        public string FailPath { get; set; }
        public string TransactionDbPath { get; set; }
        public int ResponseTimeoutSeconds { get; set; }
        public bool FiscalizationEnabled { get; set; }
    }

    public class S4HanaConfigUpdate
    {
        public string BaseUrl { get; set; }
        public string DocumentsEndpoint { get; set; }
        public string Username { get; set; }
        public string Password { get; set; }
        public string SapClient { get; set; }
        public string FromDate { get; set; }
        public string ToDate { get; set; }
    }
}