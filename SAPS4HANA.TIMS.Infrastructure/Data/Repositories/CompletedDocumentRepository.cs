using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SAPS4HANA.TIMS.Infrastructure.Data.Repositories
{
    public class CompletedDocumentRepository
    {
        private readonly SQLiteContext _context;
        private readonly ILogger<CompletedDocumentRepository> _logger;
        private const int DefaultPageSize = 20;

        public CompletedDocumentRepository(SQLiteContext context, ILogger<CompletedDocumentRepository> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task LogCompletedDocument(string docNum, string docType, string cuin, string cusn, string fiscalSeal, string qrCodePath)
        {
            try
            {
                var connection = await _context.GetConnection();

                // First check if document already exists
                using (var checkCommand = connection.CreateCommand())
                {
                    checkCommand.CommandText = @"
                    SELECT COUNT(*) 
                    FROM CompletedDocuments 
                    WHERE DocNum = @docNum";

                    checkCommand.Parameters.AddWithValue("@docNum", docNum);
                    var existingCount = Convert.ToInt32(await checkCommand.ExecuteScalarAsync());

                    if (existingCount > 0)
                    {
                        _logger.LogInformation($"Document {docNum} already marked as completed");
                        return;
                    }
                }

                // Insert new completed document
                using var command = connection.CreateCommand();
                command.CommandText = @"
                INSERT INTO CompletedDocuments 
                (DocNum, DocType, CUIN, CUSN, FiscalSeal, QRCodePath, Timestamp)
                VALUES 
                (@docNum, @docType, @cuin, @cusn, @fiscalSeal, @qrCodePath, @timestamp)";

                command.Parameters.AddWithValue("@docNum", docNum);
                command.Parameters.AddWithValue("@docType", docType);
                command.Parameters.AddWithValue("@cuin", cuin);
                command.Parameters.AddWithValue("@cusn", cusn);
                command.Parameters.AddWithValue("@fiscalSeal", fiscalSeal);
                command.Parameters.AddWithValue("@qrCodePath", qrCodePath ?? "");
                command.Parameters.AddWithValue("@timestamp", DateTime.Now.ToString("o"));

                await command.ExecuteNonQueryAsync();
                _logger.LogInformation($"Successfully logged completed document: {docNum}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to log completed document {docNum}");
            }
        }

        public async Task<(List<CompletedDocument> Documents, int TotalCount)> GetCompletedDocuments(int page = 1, int pageSize = DefaultPageSize)
        {
            try
            {
                var connection = await _context.GetConnection();
                var documents = new List<CompletedDocument>();
                int totalCount = 0;

                // Get total count first
                using (var countCommand = connection.CreateCommand())
                {
                    countCommand.CommandText = "SELECT COUNT(*) FROM CompletedDocuments";
                    totalCount = Convert.ToInt32(await countCommand.ExecuteScalarAsync());
                    _logger.LogInformation($"Total completed documents count: {totalCount}");
                }

                // Calculate offset
                int offset = (page - 1) * pageSize;

                // Get paginated data
                using var command = connection.CreateCommand();
                command.CommandText = @"
                    SELECT 
                        DocNum, 
                        DocType, 
                        CUIN, 
                        CUSN, 
                        FiscalSeal, 
                        QRCodePath, 
                        Timestamp
                    FROM CompletedDocuments 
                    ORDER BY Timestamp DESC
                    LIMIT @pageSize 
                    OFFSET @offset";

                command.Parameters.AddWithValue("@pageSize", pageSize);
                command.Parameters.AddWithValue("@offset", offset);

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    documents.Add(new CompletedDocument
                    {
                        DocNum = reader.GetString(0),
                        DocType = reader.GetString(1),
                        CUIN = reader.GetString(2),
                        CUSN = reader.GetString(3),
                        FiscalSeal = reader.GetString(4),
                        QRCodePath = reader.GetString(5),
                        Timestamp = DateTime.Parse(reader.GetString(6))
                    });
                }

                _logger.LogInformation($"Retrieved {documents.Count} completed documents for page {page} (offset: {offset}, pageSize: {pageSize})");
                return (documents, totalCount);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to get completed documents for page {page}");
                return (new List<CompletedDocument>(), 0);
            }
        }

        public async Task<List<CompletedDocument>> GetLatestCompletedDocuments(int count = DefaultPageSize)
        {
            try
            {
                var connection = await _context.GetConnection();
                var documents = new List<CompletedDocument>();

                using var command = connection.CreateCommand();
                command.CommandText = @"
                    SELECT 
                        DocNum, 
                        DocType, 
                        CUIN, 
                        CUSN, 
                        FiscalSeal, 
                        QRCodePath, 
                        Timestamp
                    FROM CompletedDocuments 
                    ORDER BY Timestamp DESC
                    LIMIT @count";

                command.Parameters.AddWithValue("@count", count);

                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    documents.Add(new CompletedDocument
                    {
                        DocNum = reader.GetString(0),
                        DocType = reader.GetString(1),
                        CUIN = reader.GetString(2),
                        CUSN = reader.GetString(3),
                        FiscalSeal = reader.GetString(4),
                        QRCodePath = reader.GetString(5),
                        Timestamp = DateTime.Parse(reader.GetString(6))
                    });
                }

                _logger.LogInformation($"Retrieved {documents.Count} latest completed documents");
                return documents;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get latest completed documents");
                return new List<CompletedDocument>();
            }
        }
    }

    public class CompletedDocument
    {
        public string DocNum { get; set; }
        public string DocType { get; set; }
        public string CUIN { get; set; }
        public string CUSN { get; set; }
        public string FiscalSeal { get; set; }
        public string QRCodePath { get; set; }
        public DateTime Timestamp { get; set; }
    }
}