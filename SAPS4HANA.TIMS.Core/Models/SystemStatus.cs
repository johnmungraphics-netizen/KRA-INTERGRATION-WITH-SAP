namespace SAPS4HANA.TIMS.Core.Models
{
    public class SystemStatus
    {
        public bool DatabaseConnection { get; set; }
        public bool DeviceConnection { get; set; }
        public bool SAPConnection { get; set; }
        public ErrorLog LastError { get; set; }
    }
}
