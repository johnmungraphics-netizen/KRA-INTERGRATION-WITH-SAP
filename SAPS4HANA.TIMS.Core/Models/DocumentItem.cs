using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System.Text.Json.Serialization;


using System.Text.Json.Serialization;

namespace SAPS4HANA.TIMS.Core.Models
{
    public class DocumentItem
    {
        [JsonPropertyName("docno")]
        public string DocNum { get; set; }

        [JsonPropertyName("item_no")]
        public int LineNum { get; set; }

        [JsonPropertyName("material")]
        public string Material { get; set; }

        [JsonPropertyName("description")]
        public string Description { get; set; }

        [JsonPropertyName("quantity")]
        public decimal Quantity { get; set; }

        [JsonPropertyName("unit_price")]
        public decimal UnitPrice { get; set; }

        [JsonPropertyName("vat_percent")]
        public decimal VatPercent { get; set; }

        [JsonPropertyName("currency")]
        public string Currency { get; set; }

        [JsonPropertyName("hscode")]
        public string HSCode { get; set; }

        [JsonPropertyName("linetotal")]
        public decimal LineTotal { get; set; }

        [JsonPropertyName("discount_percent")]
        public decimal DiscountPercent { get; set; }
    }
}
