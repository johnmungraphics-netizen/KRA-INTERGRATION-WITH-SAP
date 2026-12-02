using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using System.Data;

namespace SAPS4HANA.TIMS.Infrastructure.Data
{
    public class SQLiteContext : IDisposable
    {
        private readonly string _connectionString;
        private readonly string DatabasePath;
        private SqliteConnection _connection;
        private readonly ILogger<SQLiteContext> _logger;

        public string ConnectionString => _connectionString;

        public SQLiteContext(IOptions<SQLiteSettings> settings, ILogger<SQLiteContext> logger)
        {
            DatabasePath = settings.Value.DatabasePath;
            _connectionString = settings.Value.ConnectionString;
            _logger = logger;
        }

        public async Task<SqliteConnection> GetConnection()
        {
            if (_connection == null || _connection.State != ConnectionState.Open)
            {
                try
                {
                    _logger.LogInformation($"Opening new database connection to {DatabasePath}");
                    var dbDirectory = Path.GetDirectoryName(DatabasePath);
                    if (!string.IsNullOrEmpty(dbDirectory) && !Directory.Exists(dbDirectory))
                    {
                        Directory.CreateDirectory(dbDirectory);
                    }

                    _connection = new SqliteConnection(_connectionString);
                    await _connection.OpenAsync();
                    await InitializeDatabase();
                    _logger.LogInformation("Database connection opened successfully");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error opening database connection");
                    throw;
                }
            }
            return _connection;
        }

        public async Task InitializeDatabase()
        {
            try
            {
                _logger.LogInformation("Initializing database tables");
                using var command = _connection.CreateCommand();

                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS ErrorLogs (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        DocNum TEXT NOT NULL,
                        DocType TEXT NOT NULL,
                        ErrorMessage TEXT NOT NULL,
                        Timestamp TEXT NOT NULL,
                        IsResolved INTEGER NOT NULL DEFAULT 0,
                        Severity INTEGER NOT NULL DEFAULT 2
                    )";
                await command.ExecuteNonQueryAsync();

                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS DocumentStatus (
                        DocNum TEXT PRIMARY KEY,
                        LastAttempt TEXT NOT NULL,
                        RetryCount INTEGER NOT NULL,
                        Status TEXT NOT NULL,
                        LastError TEXT
                    )";
                await command.ExecuteNonQueryAsync();

                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS CompletedDocuments (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        DocNum TEXT NOT NULL,
                        DocType TEXT NOT NULL,
                        CUIN TEXT NOT NULL,
                        CUSN TEXT NOT NULL,
                        FiscalSeal TEXT NOT NULL,
                        QRCodePath TEXT,
                        Timestamp TEXT NOT NULL
                    )";
                await command.ExecuteNonQueryAsync();

                command.CommandText = @"
                    CREATE INDEX IF NOT EXISTS idx_error_logs_docnum ON ErrorLogs(DocNum);
                    CREATE INDEX IF NOT EXISTS idx_error_logs_resolved ON ErrorLogs(IsResolved);
                    CREATE INDEX IF NOT EXISTS idx_error_logs_timestamp ON ErrorLogs(Timestamp);
                    CREATE INDEX IF NOT EXISTS idx_completed_docs_docnum ON CompletedDocuments(DocNum);
                    CREATE INDEX IF NOT EXISTS idx_completed_docs_timestamp ON CompletedDocuments(Timestamp);
                ";
                await command.ExecuteNonQueryAsync();
                _logger.LogInformation("Database tables initialized successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing database tables");
                throw;
            }
        }

        public void Dispose()
        {
            if (_connection != null)
            {
                _connection.Dispose();
                _connection = null;
            }
        }
    }

    public class SQLiteSettings
    {
        public string DatabasePath { get; set; }
        public string ConnectionString => $"Data Source={DatabasePath};";
    }
}