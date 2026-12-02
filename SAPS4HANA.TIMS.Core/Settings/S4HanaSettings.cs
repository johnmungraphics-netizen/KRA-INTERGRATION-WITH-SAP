namespace SAPS4HANA.TIMS.Core.settings
{
    public class S4HanaSettings
    {
        private const string DEFAULT_BASE_URL = "https://172.17.22.33:44300";
        private const string DEFAULT_DOCUMENTS_ENDPOINT = "/ZREST_FISCAL/FISCAL";
        private const string DEFAULT_USERNAME = "LE_ALEX";
        private const string DEFAULT_PASSWORD = "Leysco@2025";
        private const string DEFAULT_SAP_CLIENT = "110";
        private const string DEFAULT_FROM_DATE = "20250101";
        private const string DEFAULT_TO_DATE = "20250131";

        private string _baseUrl = DEFAULT_BASE_URL;
        private string _documentsEndpoint = DEFAULT_DOCUMENTS_ENDPOINT;
        private string _username = DEFAULT_USERNAME;
        private string _password = DEFAULT_PASSWORD;
        private string _sapClient = DEFAULT_SAP_CLIENT;
        private string _fromDate = DEFAULT_FROM_DATE;
        private string _toDate = DEFAULT_TO_DATE;

        public string BaseUrl
        {
            get => _baseUrl;
            set => _baseUrl = string.IsNullOrEmpty(value) ? DEFAULT_BASE_URL : value;
        }

        public string DocumentsEndpoint
        {
            get => _documentsEndpoint;
            set => _documentsEndpoint = string.IsNullOrEmpty(value) ? DEFAULT_DOCUMENTS_ENDPOINT : value;
        }

        public string Username
        {
            get => _username;
            set => _username = string.IsNullOrEmpty(value) ? DEFAULT_USERNAME : value;
        }

        public string Password
        {
            get => _password;
            set => _password = string.IsNullOrEmpty(value) ? DEFAULT_PASSWORD : value;
        }

        public string SapClient
        {
            get => _sapClient;
            set => _sapClient = string.IsNullOrEmpty(value) ? DEFAULT_SAP_CLIENT : value;
        }

        public string FromDate
        {
            get => _fromDate;
            set => _fromDate = string.IsNullOrEmpty(value) ? DEFAULT_FROM_DATE : value;
        }

        public string ToDate
        {
            get => _toDate;
            set => _toDate = string.IsNullOrEmpty(value) ? DEFAULT_TO_DATE : value;
        }

        public string GetFullEndpointUrl(string? additionalPath = null)
        {
            var baseEndpoint = $"{BaseUrl.TrimEnd('/')}{DocumentsEndpoint}?sap-client={SapClient}";
            if (!string.IsNullOrEmpty(additionalPath))
            {
                baseEndpoint = $"{baseEndpoint}&{additionalPath}";
            }
            return baseEndpoint;
        }

        public string GetDocumentsUrl()
        {
            return $"{GetFullEndpointUrl()}&fromdate={FromDate}&todate={ToDate}";
        }

        public void Validate()
        {
            if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out _))
            {
                throw new ArgumentException($"Invalid BaseUrl: {BaseUrl}");
            }

            if (string.IsNullOrEmpty(DocumentsEndpoint))
            {
                throw new ArgumentException("DocumentsEndpoint cannot be empty");
            }

            if (string.IsNullOrEmpty(Username) || string.IsNullOrEmpty(Password))
            {
                throw new ArgumentException("Username and Password are required");
            }

            if (string.IsNullOrEmpty(SapClient))
            {
                throw new ArgumentException("SapClient cannot be empty");
            }

            // Validate dates
            if (!DateTime.TryParse(FromDate, out _))
            {
                throw new ArgumentException($"Invalid FromDate: {FromDate}");
            }

            if (!DateTime.TryParse(ToDate, out _))
            {
                throw new ArgumentException($"Invalid ToDate: {ToDate}");
            }
        }
    }
}