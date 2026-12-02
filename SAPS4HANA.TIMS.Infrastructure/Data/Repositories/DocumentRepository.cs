using Microsoft.Extensions.Logging; // Provides logging interfaces and classes.
using System; // Provides fundamental types and base classes.
using System.Collections.Generic; // Provides classes for defining generic collections.
using System.Linq; // Provides LINQ functionalities for querying collections.
using System.Text; // Provides classes for string manipulation.
using System.Threading.Tasks; // Provides types for asynchronous programming.

// Namespace defines a logical grouping of related code.
namespace SAPS4HANA.TIMS.Infrastructure.Data.Repositories
{
    // A repository class to handle database operations for DocumentStatus entities.
    public class DocumentRepository
    {
        private readonly SQLiteContext _context;
        private readonly ILogger<DocumentRepository> _logger;

        public DocumentRepository(SQLiteContext context, ILogger<DocumentRepository> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<DocumentStatus> GetDocumentStatus(string docNum)
        {
            var connection = await _context.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
            SELECT LastAttempt, RetryCount, LastError 
            FROM DocumentStatus 
            WHERE DocNum = @docNum";

            command.Parameters.AddWithValue("@docNum", docNum);

            using var reader = await command.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return new DocumentStatus
                {
                    DocNum = docNum,
                    LastAttempt = DateTime.Parse(reader.GetString(0)),
                    RetryCount = reader.GetInt32(1),
                    LastError = reader.IsDBNull(2) ? null : reader.GetString(2)
                };
            }

            return null;
        }

        /*
        public async Task UpdateDocumentStatus(string docNum, DateTime lastAttempt, string error = null)
        {
            var connection = await _context.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                INSERT OR REPLACE INTO DocumentStatus (DocNum, LastAttempt, RetryCount, LastError)
                VALUES (@docNum, @lastAttempt, 
                    COALESCE((SELECT RetryCount + 1 FROM DocumentStatus WHERE DocNum = @docNum), 1),
                    @error)";

            command.Parameters.AddWithValue("@docNum", docNum);
            command.Parameters.AddWithValue("@lastAttempt", lastAttempt.ToString("o"));
            command.Parameters.AddWithValue("@error", error ?? (object)DBNull.Value);

            await command.ExecuteNonQueryAsync();
        }
        */

        public async Task<List<DocumentStatus>> GetFailedDocuments()
        {
            var connection = await _context.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
            SELECT DocNum, LastAttempt, RetryCount, LastError 
            FROM DocumentStatus 
            WHERE LastError IS NOT NULL
            ORDER BY LastAttempt DESC";

            var documents = new List<DocumentStatus>();
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                documents.Add(new DocumentStatus
                {
                    DocNum = reader.GetString(0),
                    LastAttempt = DateTime.Parse(reader.GetString(1)),
                    RetryCount = reader.GetInt32(2),
                    LastError = reader.GetString(3)
                });
            }

            return documents;
        }
    }

    // A model class representing the status of a document.
    public class DocumentStatus
    {
        public string DocNum { get; set; } // Document number.
        public DateTime LastAttempt { get; set; } // Last attempt date.
        public int RetryCount { get; set; } // Number of retry attempts.
        public string LastError { get; set; } // Error message, if any.
    }
}
