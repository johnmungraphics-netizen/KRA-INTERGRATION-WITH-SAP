// SAPS4HANA.TIMS.Core/Interfaces/IErrorTracker.cs
using SAPS4HANA.TIMS.Core.Models;

namespace SAPS4HANA.TIMS.Core.Interfaces
{
    public interface IErrorTracker
    {
        void AddDocumentError(string docNum, string docType, string errorMessage);
        IEnumerable<ErrorDocument> GetErrors();
    }

    // Move the ErrorDocument class to Core/Models
    public class ErrorDocument
    {
        public string DocNum { get; set; }
        public string DocType { get; set; }
        public string ErrorMessage { get; set; }
        public DateTime Timestamp { get; set; }
    }
}