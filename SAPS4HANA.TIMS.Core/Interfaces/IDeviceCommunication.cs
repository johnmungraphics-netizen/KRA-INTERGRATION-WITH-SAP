// SAPS4HANA.TIMS.Core/Interfaces/IDeviceCommunication.cs
using SAPS4HANA.TIMS.Core.Models;

namespace SAPS4HANA.TIMS.Core.Interfaces
{
    public interface IDeviceCommunication
    {
        Task<bool> Initialize();
        Task<FiscalResponse> FiscalizeDocument(Document document);
        Task<FiscalResponse> GetFiscalizationStatus(string documentNumber);
    }

    public class FiscalResponse
    {
        public bool Success { get; set; }
        public string Vbeln { get; set; }  // Document number from SAP
        public string CUSN { get; set; }   // DTR Serial Number
        public string CUIN { get; set; }   // Control Code
        public string FiscalSeal { get; set; }  // QR Code content
        public string Status { get; set; } = "1";  // Default to success status
        public string QRCodePath { get; set; }
        public string ErrorMessage { get; set; }  // Added for error handling
        public string FiscalError { get; set; }   // For SAP table
        public DateTime ResponseTime { get; set; }
    }
}
