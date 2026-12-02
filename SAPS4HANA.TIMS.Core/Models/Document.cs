using System.Text.Json.Serialization;
using SAPS4HANA.TIMS.Core.Enums;

using System.Text.Json.Serialization;

namespace SAPS4HANA.TIMS.Core.Models
{
    public class Document
    {
        [JsonPropertyName("docno")]
        public string DocNum { get; set; }

        [JsonPropertyName("docdate")]
        public string DocDate { get; set; }

        [JsonPropertyName("customer_code")]
        public string CustomerCode { get; set; }

        [JsonPropertyName("tax_id")]
        public string CustomerPIN { get; set; }

        [JsonPropertyName("net_value")]
        public decimal DocTotal { get; set; }

        [JsonPropertyName("currency")]
        public string Currency { get; set; }

        [JsonPropertyName("doctype")]
        public string DocType { get; set; }

        [JsonPropertyName("vattotal")]
        public decimal VatTotal { get; set; }

        [JsonPropertyName("basedoc")]
        public string BaseDoc { get; set; }

        [JsonPropertyName("basecuin")]
        public string BaseCUIN { get; set; }

        [JsonPropertyName("items")]
        public List<DocumentItem> Items { get; set; }

        public DocumentType DocumentType => DocType == "CN" ? DocumentType.CreditNote : DocumentType.Invoice;

        public string CUIN { get; set; }
        public byte[] QRCodeImage { get; set; }

        [JsonPropertyName("FISCALERROR")]  // Changed to match SAP's casing
        public string FiscalError { get; set; }
        public string Status { get; set; }


        [JsonIgnore]
        public string DocumentStatus =>
        !string.IsNullOrEmpty(CUIN) ? "Completed" :
        !string.IsNullOrEmpty(FiscalError) ? "Error" : "Pending";
    }
}