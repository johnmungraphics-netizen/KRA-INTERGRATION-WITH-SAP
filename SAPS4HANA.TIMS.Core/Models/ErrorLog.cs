// SAPS4HANA.TIMS.Core/Models/ErrorLog.cs
namespace SAPS4HANA.TIMS.Core.Models
{
    public class ErrorLog
    {
        public int Id { get; set; }
        public string DocNum { get; set; }
        public string DocType { get; set; }
        public string ErrorMessage { get; set; }
        public DateTime Timestamp { get; set; }
        public bool IsResolved { get; set; }
        public ErrorSeverity Severity { get; set; }
    }

    public enum ErrorSeverity
    {
        Information,
        Warning,
        Error
    }
}