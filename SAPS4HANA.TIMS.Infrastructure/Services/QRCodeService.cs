using QRCoder;
using Microsoft.Extensions.Options;
using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.Models;
using SAPS4HANA.TIMS.Infrastructure.Data;
using System.Data;

namespace SAPS4HANA.TIMS.Infrastructure.Services
{
    public class QRCodeService : IQRCodeService, IDisposable
    {
        private readonly string _qrCodesPath;
        private readonly ILogService _logService;
        private readonly SQLiteContext _dbContext;
        private bool _disposed;

        public QRCodeService(
            IOptions<DTRSettings> settings,
            ILogService logService,
            SQLiteContext dbContext)
        {
            _qrCodesPath = settings.Value.QRCodesPath;
            _logService = logService;
            _dbContext = dbContext;
            EnsureQRCodeDirectory();
        }

        private void EnsureQRCodeDirectory()
        {
            try
            {
                if (!Directory.Exists(_qrCodesPath))
                {
                    Directory.CreateDirectory(_qrCodesPath);
                    _logService.LogInformation($"Created QR codes directory: {_qrCodesPath}");
                }
            }
            catch (Exception ex)
            {
                _logService.LogError($"Failed to create QR codes directory: {ex.Message}", ex);
                throw;
            }
        }

        public QRCodeResult GenerateQRCode(string url, string docNum)
        {
            if (string.IsNullOrEmpty(url))
                throw new ArgumentException("URL cannot be null or empty", nameof(url));
            if (string.IsNullOrEmpty(docNum))
                throw new ArgumentException("Document number cannot be null or empty", nameof(docNum));

            try
            {
                _logService.LogInformation($"Generating QR code for document in qrcode service: {docNum} with URL: {url}");

                using var qrGenerator = new QRCodeGenerator();
                using var qrCodeData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
                using var qrCode = new BitmapByteQRCode(qrCodeData);

                var qrCodeImage = qrCode.GetGraphic(25);

                string fileName = $"QR_{docNum}_{DateTime.Now:yyyyMMddHHmmss}.png";
                string filePath = Path.Combine(_qrCodesPath, fileName);

                File.WriteAllBytes(filePath, qrCodeImage);
                _logService.LogInformation($"Saved QR code to file: {filePath}");

                /* Commenting out database write operations
                Task.Run(() => SaveQRPathToDatabase(docNum, url, filePath))
                    .ContinueWith(t =>
                    {
                        if (t.IsFaulted)
                        {
                            _logService.LogError($"Failed to save QR code path to database: {t.Exception?.Message}");
                        }
                    });
                */

                return new QRCodeResult
                {
                    QRCodePath = filePath,
                    OriginalUrl = url,
                    QRCodeImage = qrCodeImage
                };
            }
            catch (Exception ex)
            {
                _logService.LogError($"Failed to generate QR code for document {docNum}: {ex.Message}", ex);
                throw;
            }
        }

        public async Task<string> GetQRCodePath(string docNum)
        {
            var connection = await _dbContext.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = "SELECT FilePath FROM QRCodePaths WHERE DocNum = @docNum";
            command.Parameters.AddWithValue("@docNum", docNum);

            var result = await command.ExecuteScalarAsync();
            return result?.ToString();
        }

        /*
        private async Task SaveQRPathToDatabase(string docNum, string url, string filePath)
        {
            var connection = await _dbContext.GetConnection();
            if (connection.State != ConnectionState.Open)
                await connection.OpenAsync();

            using var transaction = connection.BeginTransaction();
            try
            {
                using (var upsertCmd = connection.CreateCommand())
                {
                    upsertCmd.Transaction = transaction;
                    upsertCmd.CommandText = @"
                        INSERT OR REPLACE INTO QRCodePaths 
                            (DocNum, FilePath, FiscalSeal, CreatedDate)
                        VALUES 
                            (@docNum, @filePath, @fiscalSeal, @createdDate)";

                    upsertCmd.Parameters.AddWithValue("@docNum", docNum);
                    upsertCmd.Parameters.AddWithValue("@filePath", filePath);
                    upsertCmd.Parameters.AddWithValue("@fiscalSeal", url);
                    upsertCmd.Parameters.AddWithValue("@createdDate", DateTime.UtcNow.ToString("O"));

                    await upsertCmd.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();
                _logService.LogInformation($"Successfully saved QR code path to database for document {docNum}");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logService.LogError($"Failed to save QR code path to database for document {docNum}: {ex.Message}", ex);
                throw;
            }
        }
        */

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
                return;

            if (disposing)
            {
                _dbContext?.Dispose();
            }

            _disposed = true;
        }
    }
}