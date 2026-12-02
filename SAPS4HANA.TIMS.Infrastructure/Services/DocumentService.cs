

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text;
using SAPS4HANA.TIMS.Core.settings;
using SAPS4HANA.TIMS.Core.Models;
using SAPS4HANA.TIMS.Core.Enums;
using SAPS4HANA.TIMS.Core.Interfaces;

namespace SAPS4HANA.TIMS.Infrastructure.Services
{
    public class DocumentService : IDocumentService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<DocumentService> _logger;
        private readonly JsonSerializerOptions _jsonOptions;
        private readonly IOptions<S4HanaSettings> _s4HanaSettings;
        private readonly IOptionsMonitor<DTRSettings> _dtrSettings;

        // Default values with updated date format
        private const string DEFAULT_BASE_URL = "https://172.17.22.33:44300";
        private const string DEFAULT_ENDPOINT = "/ZREST_FISCAL/FISCAL";
        private const string DEFAULT_USERNAME = "LE_ALEX";
        private const string DEFAULT_PASSWORD = "Leysco@2025";
        private const string DEFAULT_SAP_CLIENT = "110";
        private const string DEFAULT_FROM_DATE = "20250101";  // Updated format
        private const string DEFAULT_TO_DATE = "20250304";    // Updated format

        public DocumentService(
            HttpClient httpClient,
            ILogger<DocumentService> logger,
            IOptions<S4HanaSettings> s4HanaSettings,
            IOptionsMonitor<DTRSettings> dtrSettings)
        {
            _httpClient = httpClient;
            _logger = logger;
            _s4HanaSettings = s4HanaSettings;

            _jsonOptions = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            };

            _httpClient.BaseAddress = null;
            _httpClient.DefaultRequestHeaders.Clear();
            _dtrSettings = dtrSettings;
        }

        private string FormatDateForSAP(string date)
        {
            // First, try to parse as YYYYMMDD
            if (DateTime.TryParseExact(date, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out _))
            {
                return date;
            }

            // If it's in a different format, try to parse and convert
            if (DateTime.TryParse(date, out DateTime parsedDate))
            {
                return parsedDate.ToString("yyyyMMdd");
            }

            // If all parsing fails, return original
            return date;
        }

        public async Task<List<Document>> GetPendingDocuments()
        {
            if (!_dtrSettings.CurrentValue.FiscalizationEnabled)
            {
                _logger.LogInformation("Fiscalization is disabled. No documents will be fetched.");
                return new List<Document>();
            }

            try
            {
                var baseUrl = !string.IsNullOrEmpty(_s4HanaSettings.Value?.BaseUrl)
                    ? _s4HanaSettings.Value.BaseUrl
                    : DEFAULT_BASE_URL;

                var endpoint = !string.IsNullOrEmpty(_s4HanaSettings.Value?.DocumentsEndpoint)
                    ? _s4HanaSettings.Value.DocumentsEndpoint
                    : DEFAULT_ENDPOINT;

                var client = !string.IsNullOrEmpty(_s4HanaSettings.Value?.SapClient)
                    ? _s4HanaSettings.Value.SapClient
                    : DEFAULT_SAP_CLIENT;

                var username = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Username)
                    ? _s4HanaSettings.Value.Username
                    : DEFAULT_USERNAME;

                var password = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Password)
                    ? _s4HanaSettings.Value.Password
                    : DEFAULT_PASSWORD;

                var url = $"{baseUrl}{endpoint}?sap-client={client}&fromdate=20250101&todate=20250304";

                _logger.LogInformation($"Fetching documents from S4HANA using URL: {url}");

                var request = new HttpRequestMessage(HttpMethod.Get, url);

                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Basic",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes($"{username}:{password}"))
                );
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));
                request.Headers.Add("Connection", "keep-alive");
                request.Headers.Add("Cache-Control", "no-cache");

                var response = await _httpClient.SendAsync(request);
                _logger.LogInformation($"Response status code: {response.StatusCode}");

                var content = await response.Content.ReadAsStringAsync();
                _logger.LogInformation($"Raw response content: {content}");

                if (response.IsSuccessStatusCode)
                {
                    if (string.IsNullOrWhiteSpace(content))
                    {
                        _logger.LogInformation("No documents found (empty content)");
                        return new List<Document>();
                    }

                    try
                    {
                        var documents = JsonSerializer.Deserialize<List<Document>>(content, _jsonOptions);
                        var pendingDocs = documents?.Where(d => string.IsNullOrEmpty(d.CUIN)).ToList() ?? new List<Document>();
                        _logger.LogInformation($"Successfully retrieved {pendingDocs.Count} pending documents");
                        return pendingDocs;
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogError($"JSON parsing error. Content: {content.Substring(0, Math.Min(content.Length, 500))}...");
                        throw;
                    }
                }
                else
                {
                    _logger.LogWarning($"Request failed with status {response.StatusCode}. Content: {content}");
                    response.EnsureSuccessStatusCode();
                    return new List<Document>();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Failed to retrieve documents from S4HANA: {ex.Message}");
                throw;
            }
        }

        public class SapResponse
        {
            public string TYPE { get; set; }
            public string ID { get; set; }
            public int NUMBER { get; set; }
            public string MESSAGE { get; set; }
            public string LOG_NO { get; set; }
            public int LOG_MSG_NO { get; set; }
            public string MESSAGE_V1 { get; set; }
            public string MESSAGE_V2 { get; set; }
            public string MESSAGE_V3 { get; set; }
            public string MESSAGE_V4 { get; set; }
            public string PARAMETER { get; set; }
            public int ROW { get; set; }
            public string FIELD { get; set; }
            public string SYSTEM { get; set; }
        }

        public async Task<bool> UpdateFiscalizationStatus(string docNum, FiscalResponse response)
        {
            try
            {
                if (string.IsNullOrEmpty(docNum))
                {
                    _logger.LogError("Document number cannot be null or empty");
                    return false;
                }

                var baseUrl = !string.IsNullOrEmpty(_s4HanaSettings.Value?.BaseUrl)
                    ? _s4HanaSettings.Value.BaseUrl
                    : DEFAULT_BASE_URL;

                var endpoint = !string.IsNullOrEmpty(_s4HanaSettings.Value?.DocumentsEndpoint)
                    ? _s4HanaSettings.Value.DocumentsEndpoint
                    : DEFAULT_ENDPOINT;

                var client = !string.IsNullOrEmpty(_s4HanaSettings.Value?.SapClient)
                    ? _s4HanaSettings.Value.SapClient
                    : DEFAULT_SAP_CLIENT;

                var username = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Username)
                    ? _s4HanaSettings.Value.Username
                    : DEFAULT_USERNAME;

                var password = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Password)
                    ? _s4HanaSettings.Value.Password
                    : DEFAULT_PASSWORD;

                var updateData = new
                {
                    vbeln = docNum,
                    cusn = response.CUSN ?? "",
                    cuin = response.CUIN ?? "",
                    fiscalerror = response.FiscalError ?? "",
                    fiscalseal = response.FiscalSeal ?? "",
                    status = response.Success ? "1" : "2",
                    qrcodepath = response.QRCodePath ?? ""
                };

                var json = JsonSerializer.Serialize(updateData, _jsonOptions);
                _logger.LogDebug($"Sending update to SAP for document {docNum}: {json}");

                var url = $"{baseUrl}{endpoint}?sap-client={client}";
                var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };

                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Basic",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes($"{username}:{password}"))
                );

                var postResponse = await _httpClient.SendAsync(request);
                var responseContent = await postResponse.Content.ReadAsStringAsync();

                _logger.LogDebug($"SAP update response: {responseContent}");

                if (postResponse.IsSuccessStatusCode)
                {
                    try
                    {
                        var sapResponse = JsonSerializer.Deserialize<SapResponse>(responseContent, _jsonOptions);
                        if (sapResponse != null &&
                            sapResponse.TYPE?.Equals("S", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            _logger.LogInformation($"Successfully updated document {docNum} in SAP");
                            return true;
                        }
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogError(ex, $"Failed to parse SAP response for document {docNum}");
                    }
                }

                _logger.LogWarning($"SAP returned non-success response for document {docNum}: {responseContent}");
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to update fiscalization status for document {docNum}");
                return false;
            }
        }

        public async Task<bool> MarkDocumentAsFailed(string docNum, string error)
        {
            try
            {
                var baseUrl = !string.IsNullOrEmpty(_s4HanaSettings.Value?.BaseUrl)
                    ? _s4HanaSettings.Value.BaseUrl
                    : DEFAULT_BASE_URL;

                var endpoint = !string.IsNullOrEmpty(_s4HanaSettings.Value?.DocumentsEndpoint)
                    ? _s4HanaSettings.Value.DocumentsEndpoint
                    : DEFAULT_ENDPOINT;

                var client = !string.IsNullOrEmpty(_s4HanaSettings.Value?.SapClient)
                    ? _s4HanaSettings.Value.SapClient
                    : DEFAULT_SAP_CLIENT;

                var username = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Username)
                    ? _s4HanaSettings.Value.Username
                    : DEFAULT_USERNAME;

                var password = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Password)
                    ? _s4HanaSettings.Value.Password
                    : DEFAULT_PASSWORD;

                var updateData = new
                {
                    vbeln = docNum,
                    cusn = "",
                    cuin = "",
                    fiscalerror = error,
                    fiscalseal = "",
                    status = "3",
                    qrcodepath = ""
                };

                var json = JsonSerializer.Serialize(updateData, _jsonOptions);
                var url = $"{baseUrl}{endpoint}?sap-client={client}";

                var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };

                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Basic",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes($"{username}:{password}"))
                );

                var response = await _httpClient.SendAsync(request);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode && responseContent.Contains("\"type\":\"S\""))
                {
                    _logger.LogInformation($"Successfully marked document {docNum} as failed in SAP");
                    return true;
                }
                else
                {
                    _logger.LogWarning($"Failed to mark document {docNum} as failed: {responseContent}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error marking document {docNum} as failed");
                return false;
            }
        }

        public async Task<bool> DeleteDocument(string docNum)
        {
            try
            {
                if (!_dtrSettings.CurrentValue.FiscalizationEnabled)
                {
                    _logger.LogInformation("Fiscalization is disabled. Document will not be deleted.");
                    return false;
                }

                var baseUrl = !string.IsNullOrEmpty(_s4HanaSettings.Value?.BaseUrl)
                    ? _s4HanaSettings.Value.BaseUrl
                    : DEFAULT_BASE_URL;

                var endpoint = !string.IsNullOrEmpty(_s4HanaSettings.Value?.DocumentsEndpoint)
                    ? _s4HanaSettings.Value.DocumentsEndpoint
                    : DEFAULT_ENDPOINT;

                var client = !string.IsNullOrEmpty(_s4HanaSettings.Value?.SapClient)
                    ? _s4HanaSettings.Value.SapClient
                    : DEFAULT_SAP_CLIENT;

                var username = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Username)
                    ? _s4HanaSettings.Value.Username
                    : DEFAULT_USERNAME;

                var password = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Password)
                    ? _s4HanaSettings.Value.Password
                    : DEFAULT_PASSWORD;

                var url = $"{baseUrl}{endpoint}?sap-client={client}";

                _logger.LogInformation($"Deleting document from S4HANA using URL: {url}");

                var request = new HttpRequestMessage(HttpMethod.Delete, url);

                var payload = new { vbeln = docNum };
                var json = JsonSerializer.Serialize(payload, _jsonOptions);
                _logger.LogDebug($"Sending delete request to SAP for document {docNum}: {json}");

                request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                // Add Basic Authentication header
                var authHeader = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{username}:{password}"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", authHeader);

                // Add required headers
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                request.Headers.Add("Connection", "keep-alive");
                request.Headers.Add("Cache-Control", "no-cache");

                _httpClient.DefaultRequestHeaders.Clear();
                var response = await _httpClient.SendAsync(request);
                var content = await response.Content.ReadAsStringAsync();

                _logger.LogInformation($"Response status code: {response.StatusCode}");
                _logger.LogInformation($"Raw response content: {content}");

                // Check for successful status code
                if (response.IsSuccessStatusCode)
                {
                    try
                    {
                        // Parse SAP response
                        if (!string.IsNullOrWhiteSpace(content))
                        {
                            var sapResponse = JsonSerializer.Deserialize<SapResponse>(content, _jsonOptions);

                            // Check for SAP success type "S"
                            if (sapResponse != null &&
                                sapResponse.TYPE?.Equals("S", StringComparison.OrdinalIgnoreCase) == true)
                            {
                                _logger.LogInformation($"Successfully deleted document {docNum} from SAP. Message: {sapResponse.MESSAGE}");
                                return true;
                            }
                            else if (sapResponse != null)
                            {
                                _logger.LogWarning($"SAP returned non-success type for document {docNum}. Type: {sapResponse.TYPE}, Message: {sapResponse.MESSAGE}");
                            }
                        }
                        else
                        {
                            // For empty content, check sap-server header
                            if (response.Headers.Contains("sap-server"))
                            {
                                _logger.LogInformation($"Successfully deleted document {docNum} from SAP (verified by sap-server header)");
                                return true;
                            }
                        }
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogError($"JSON parsing error for document {docNum}. Content: {content.Substring(0, Math.Min(content.Length, 500))}...");
                        if (response.Headers.Contains("sap-server"))
                        {
                            return true; // Consider it successful if we have the sap-server header
                        }
                    }
                }
                else if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    _logger.LogError($"Authentication failed for document {docNum}. Please check credentials.");
                    return false;
                }

                _logger.LogWarning($"SAP returned unexpected response for document {docNum} delete. Status: {response.StatusCode}, Content: {content}");
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to delete document {docNum} from SAP");
                return false;
            }
        }



        public async Task<bool> UpdateDocumentTypes(DocumentTypesRequest request)
        {
            try
            {
                if (request == null)
                {
                    _logger.LogError("Document types request cannot be null");
                    return false;
                }

                var baseUrl = !string.IsNullOrEmpty(_s4HanaSettings.Value?.BaseUrl)
                    ? _s4HanaSettings.Value.BaseUrl
                    : DEFAULT_BASE_URL;

                var endpoint = !string.IsNullOrEmpty(_s4HanaSettings.Value?.DocumentsEndpoint)
                    ? _s4HanaSettings.Value.DocumentsEndpoint
                    : "/ZREST_FISCAL/CONFIG";  // Changed to match your URL structure

                var client = !string.IsNullOrEmpty(_s4HanaSettings.Value?.SapClient)
                    ? _s4HanaSettings.Value.SapClient
                    : DEFAULT_SAP_CLIENT;

                var username = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Username)
                    ? _s4HanaSettings.Value.Username
                    : DEFAULT_USERNAME;

                var password = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Password)
                    ? _s4HanaSettings.Value.Password
                    : DEFAULT_PASSWORD;

                var updateData = new
                {
                    invoice_type = request.invoice_type ?? "",
                    credit_type = request.credit_type ?? ""
                };

                var json = JsonSerializer.Serialize(updateData, _jsonOptions);
                _logger.LogDebug($"Sending document types update to SAP: {json}");

                var url = $"{baseUrl}{endpoint}?sap-client={client}";
                var httpRequest = new HttpRequestMessage(HttpMethod.Put, url)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };

                httpRequest.Headers.Authorization = new AuthenticationHeaderValue(
                    "Basic",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes($"{username}:{password}"))
                );

                var putResponse = await _httpClient.SendAsync(httpRequest);
                var responseContent = await putResponse.Content.ReadAsStringAsync();

                _logger.LogDebug($"SAP update response: {responseContent}");

                if (putResponse.IsSuccessStatusCode)
                {
                    try
                    {
                        var sapResponse = JsonSerializer.Deserialize<SapResponse>(responseContent, _jsonOptions);
                        if (sapResponse != null &&
                            sapResponse.TYPE?.Equals("S", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            _logger.LogInformation("Successfully updated document types in SAP");
                            return true;
                        }
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogError(ex, "Failed to parse SAP response for document types update");
                    }
                }

                _logger.LogWarning($"SAP returned non-success response for document types update: {responseContent}");
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to update document types");
                return false;
            }
        }

        public async Task<DocumentTypesResponse> GetDocumentTypes()
        {
            try
            {
                var baseUrl = !string.IsNullOrEmpty(_s4HanaSettings.Value?.BaseUrl)
                    ? _s4HanaSettings.Value.BaseUrl
                    : DEFAULT_BASE_URL;

                var endpoint = !string.IsNullOrEmpty(_s4HanaSettings.Value?.DocumentsEndpoint)
                    ? _s4HanaSettings.Value.DocumentsEndpoint
                    //: "/ZREST_FISCAL/FISCAL";  // Changed to match the GET method endpoint
                    : "/ZREST_FISCAL/FISCAL";  // Use same endpoint for both get and update

                var client = !string.IsNullOrEmpty(_s4HanaSettings.Value?.SapClient)
                    ? _s4HanaSettings.Value.SapClient
                    : DEFAULT_SAP_CLIENT;

                var username = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Username)
                    ? _s4HanaSettings.Value.Username
                    : DEFAULT_USERNAME;

                var password = !string.IsNullOrEmpty(_s4HanaSettings.Value?.Password)
                    ? _s4HanaSettings.Value.Password
                    : DEFAULT_PASSWORD;

                var url = $"{baseUrl}{endpoint}?sap-client={client}&get_config=X";  // Added parameter to indicate config request
                var request = new HttpRequestMessage(HttpMethod.Get, url);

                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Basic",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes($"{username}:{password}"))
                );

                var response = await _httpClient.SendAsync(request);
                var responseContent = await response.Content.ReadAsStringAsync();

                // Add these logs
                _logger.LogInformation($"Response Status Code: {response.StatusCode}");
                _logger.LogInformation($"Raw Response Content: '{responseContent}'"); // Note the quotes to show empty content
                _logger.LogInformation($"Response Content Length: {responseContent?.Length ?? 0}");
                _logger.LogInformation($"Response Headers: {string.Join(", ", response.Headers.Select(h => $"{h.Key}={string.Join(",", h.Value)}"))}");

                if (response.IsSuccessStatusCode)
                {
                    try
                    {
                        var result = JsonSerializer.Deserialize<List<DocumentType>>(responseContent, _jsonOptions);
                        if (result != null && result.Any())
                        {
                            var docType = result.FirstOrDefault() ?? new DocumentType();
                            return new DocumentTypesResponse
                            {
                                invoice_type = docType.invoice_type,
                                credit_type = docType.credit_type
                            };
                        }

                       
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogError(ex, "Failed to parse SAP response for document types");
                        throw;
                    }
                }

                _logger.LogWarning($"SAP returned non-success response: {responseContent}");
                throw new Exception($"Failed to get document types: {responseContent}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get document types from SAP");
                throw;
            }
        }

        // Add this class to handle the deserialization
        public class DocumentType
        {
            public string mandt { get; set; }
            public string invoice_type { get; set; }
            public string credit_type { get; set; }
        }

    }
}