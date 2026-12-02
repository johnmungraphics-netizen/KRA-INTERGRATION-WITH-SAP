using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using SAPS4HANA.TIMS.Core.Models;

namespace SAPS4HANA.TIMS.Infrastructure.Data.Repositories
{
    public class ErrorLogRepository
    {
        private readonly SQLiteContext _context;
        private readonly ILogger<ErrorLogRepository> _logger;

        public ErrorLogRepository(SQLiteContext context, ILogger<ErrorLogRepository> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task LogDocumentError(string docNum, string docType, string errorMessage)
        {
            try
            {
                var connection = await _context.GetConnection();

                // First check if an unresolved error already exists for this document
                using (var checkCommand = connection.CreateCommand())
                {
                    checkCommand.CommandText = @"
                    SELECT COUNT(*) 
                    FROM ErrorLogs 
                    WHERE DocNum = @docNum 
                    AND IsResolved = 0";

                    checkCommand.Parameters.AddWithValue("@docNum", docNum);
                    var existingCount = Convert.ToInt32(await checkCommand.ExecuteScalarAsync());

                    if (existingCount > 0)
                    {
                        _logger.LogInformation($"Skipping duplicate error for document {docNum}");
                        return;
                    }
                }

                // If no unresolved error exists, insert new error
                using (var insertCommand = connection.CreateCommand())
                {
                    insertCommand.CommandText = @"
                    INSERT INTO ErrorLogs (DocNum, DocType, ErrorMessage, Timestamp, IsResolved, Severity)
                    VALUES (@docNum, @docType, @errorMessage, @timestamp, 0, @severity)";

                    insertCommand.Parameters.AddWithValue("@docNum", docNum);
                    insertCommand.Parameters.AddWithValue("@docType", docType);
                    insertCommand.Parameters.AddWithValue("@errorMessage", errorMessage);
                    insertCommand.Parameters.AddWithValue("@timestamp", DateTime.Now.ToString("o"));
                    insertCommand.Parameters.AddWithValue("@severity", (int)ErrorSeverity.Error);

                    await insertCommand.ExecuteNonQueryAsync();
                    _logger.LogInformation($"Logged new error for document {docNum}: {errorMessage}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to log error for document {docNum}");
            }
        }

        public async Task<List<ErrorLog>> GetActiveErrors()
        {
            try
            {
                _logger.LogInformation("Getting active errors from database");
                var connection = await _context.GetConnection();
                using var command = connection.CreateCommand();

                command.CommandText = @"
                SELECT 
                    Id, 
                    DocNum, 
                    DocType, 
                    ErrorMessage, 
                    Timestamp, 
                    IsResolved, 
                    Severity
                FROM ErrorLogs 
                WHERE IsResolved = 0 
                ORDER BY Timestamp DESC";

                var errors = new List<ErrorLog>();
                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var error = new ErrorLog
                    {
                        Id = reader.GetInt32(0),
                        DocNum = reader.GetString(1),
                        DocType = reader.GetString(2),
                        ErrorMessage = reader.GetString(3),
                        Timestamp = DateTime.Parse(reader.GetString(4)),
                        IsResolved = reader.GetInt32(5) == 1,
                        Severity = (ErrorSeverity)reader.GetInt32(6)
                    };
                    errors.Add(error);
                }

                _logger.LogInformation($"Retrieved {errors.Count} active errors");
                return errors;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get active errors");
                return new List<ErrorLog>();
            }
        }

        public async Task<bool> MarkAsResolved(string docNum)
        {
            try
            {
                var connection = await _context.GetConnection();
                using var command = connection.CreateCommand();

                command.CommandText = @"
                UPDATE ErrorLogs 
                SET IsResolved = 1 
                WHERE DocNum = @docNum 
                AND IsResolved = 0";

                command.Parameters.AddWithValue("@docNum", docNum);

                var rowsAffected = await command.ExecuteNonQueryAsync();
                _logger.LogInformation($"Marked {rowsAffected} errors as resolved for document {docNum}");
                return rowsAffected > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to mark errors as resolved for document {docNum}");
                return false;
            }
        }

        public async Task<List<ErrorLog>> GetRecentErrors(int count)
        {
            try
            {
                var connection = await _context.GetConnection();
                using var command = connection.CreateCommand();

                command.CommandText = @"
                SELECT Id, DocNum, DocType, ErrorMessage, Timestamp, IsResolved, Severity
                FROM ErrorLogs 
                ORDER BY Timestamp DESC
                LIMIT @count";

                command.Parameters.AddWithValue("@count", count);

                var errors = new List<ErrorLog>();
                using var reader = await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    errors.Add(new ErrorLog
                    {
                        Id = reader.GetInt32(0),
                        DocNum = reader.GetString(1),
                        DocType = reader.GetString(2),
                        ErrorMessage = reader.GetString(3),
                        Timestamp = DateTime.Parse(reader.GetString(4)),
                        IsResolved = reader.GetInt32(5) == 1,
                        Severity = (ErrorSeverity)reader.GetInt32(6)
                    });
                }

                return errors;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get recent errors");
                return new List<ErrorLog>();
            }
        }
    }
}