using SAPS4HANA.TIMS.Core.Models;

namespace SAPS4HANA.TIMS.Core.Interfaces
{
    public interface IQRCodeService
    {
        QRCodeResult GenerateQRCode(string url, string docNum);
    }

    public class QRCodeResult
    {
        public string QRCodePath { get; set; }
        public string OriginalUrl { get; set; }
        public byte[] QRCodeImage { get; set; }
    }
}