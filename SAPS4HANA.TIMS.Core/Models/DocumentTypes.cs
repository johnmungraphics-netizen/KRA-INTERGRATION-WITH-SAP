namespace SAPS4HANA.TIMS.Core.Models
{
    public class DocumentTypesRequest
    {
        public string mandt { get; set; }
        public string invoice_type { get; set; }
        public string credit_type { get; set; }
    }

    public class DocumentTypesResponse
    {
        public string mandt { get; set; }
        public string invoice_type { get; set; }
        public string credit_type { get; set; }
    }
}