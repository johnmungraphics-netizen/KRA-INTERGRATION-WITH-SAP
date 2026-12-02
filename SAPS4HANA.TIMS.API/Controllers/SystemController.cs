using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SAPS4HANA.TIMS.Core.Models;
using System.Text.Json;

namespace SAPS4HANA.TIMS.API.Controllers
{
    [ApiController]
    [Route("api/system")]
    public class SystemController : ControllerBase
    {
        private readonly IOptionsMonitor<DTRSettings> _settings;
        private readonly IConfiguration _configuration;
        private readonly ILogger<SystemController> _logger;
        private static readonly object _lockObject = new object();

        public SystemController(
            IOptionsMonitor<DTRSettings> settings,
            IConfiguration configuration,
            ILogger<SystemController> logger)
        {
            _settings = settings;
            _configuration = configuration;
            _logger = logger;
        }

        [HttpGet("fiscalization/status")]
        public IActionResult GetFiscalizationStatus()
        {
            try
            {
                var configDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Leysco TIMS-SAP Integration"
                );
                var configPath = Path.Combine(configDir, "appsettings.api.json");

                lock (_lockObject)
                {
                    if (!System.IO.File.Exists(configPath))
                    {
                        _logger.LogError("Configuration file not found at: {path}", configPath);
                        return StatusCode(500, new { error = "Configuration file not found" });
                    }

                    var jsonString = System.IO.File.ReadAllText(configPath);
                    var jsonDoc = JsonDocument.Parse(jsonString);
                    var root = jsonDoc.RootElement;

                    bool enabled = false;
                    if (root.TryGetProperty("DTRSettings", out JsonElement dtrSettings) &&
                        dtrSettings.TryGetProperty("FiscalizationEnabled", out JsonElement fiscalizationEnabled))
                    {
                        enabled = fiscalizationEnabled.GetBoolean();
                    }

                    return Ok(new { enable = enabled });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get fiscalization status");
                return StatusCode(500, new { error = "Failed to get fiscalization status" });
            }
        }

        public class ToggleRequest
        {
            public bool Enable { get; set; }
        }

        [HttpPost("fiscalization/toggle")]
        public IActionResult ToggleFiscalization([FromBody] ToggleRequest request)
        {
            try
            {
                _logger.LogInformation("Backend: Received toggle request with enable={enable}", request.Enable);

                var configDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Leysco TIMS-SAP Integration"
                );
                var configPath = Path.Combine(configDir, "appsettings.api.json");

                lock (_lockObject)
                {
                    // Let's verify the current state before change
                    var jsonString = System.IO.File.ReadAllText(configPath);
                    var document = JsonDocument.Parse(jsonString);
                    var root = document.RootElement;

                    _logger.LogInformation("Current config before update: {config}", jsonString);

                    var newConfig = new Dictionary<string, object>();
                    foreach (JsonProperty property in root.EnumerateObject())
                    {
                        if (property.Name == "DTRSettings")
                        {
                            var dtrSettings = new Dictionary<string, object>();
                            foreach (JsonProperty setting in property.Value.EnumerateObject())
                            {
                                if (setting.Name == "FiscalizationEnabled")
                                {
                                    // Make sure we're using the incoming enable parameter
                                    dtrSettings[setting.Name] = request.Enable;
                                    _logger.LogInformation("Setting FiscalizationEnabled to: {state}", request.Enable);
                                }
                                else
                                {
                                    dtrSettings[setting.Name] = JsonSerializer.Deserialize<object>(setting.Value.GetRawText());
                                }
                            }
                            newConfig[property.Name] = dtrSettings;
                        }
                        else
                        {
                            newConfig[property.Name] = JsonSerializer.Deserialize<object>(property.Value.GetRawText());
                        }
                    }

                    var options = new JsonSerializerOptions { WriteIndented = true };
                    var newJsonString = JsonSerializer.Serialize(newConfig, options);

                    _logger.LogInformation("New config to write: {config}", newJsonString);
                    System.IO.File.WriteAllText(configPath, newJsonString);

                    // Verify what was written
                    var verifyConfig = JsonDocument.Parse(System.IO.File.ReadAllText(configPath));
                    bool actualState = verifyConfig.RootElement
                        .GetProperty("DTRSettings")
                        .GetProperty("FiscalizationEnabled")
                        .GetBoolean();

                    _logger.LogInformation("Verified state after write: {state}", actualState);

                    // Force configuration reload
                    if (_configuration is IConfigurationRoot configRoot)
                    {
                        configRoot.Reload();
                    }

                    return Ok(new { enable = actualState });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to toggle fiscalization");
                return StatusCode(500, new { error = "Failed to toggle fiscalization" });
            }
        }
    }
}