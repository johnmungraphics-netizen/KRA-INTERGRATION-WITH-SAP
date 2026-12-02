// SAPS4HANA.TIMS.API/Controllers/StatusController.cs
using Microsoft.AspNetCore.Mvc;
using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.Models;
using SAPS4HANA.TIMS.Infrastructure.Data;
using System.Data;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.Models;
using SAPS4HANA.TIMS.Infrastructure.Data;
using Dapper;
using System.Data;


namespace SAPS4HANA.TIMS.API.Controllers
{
    // SAPS4HANA.TIMS.API/Controllers/StatusController.cs
    [ApiController]
    [Route("api/[controller]")]
    public class StatusController : ControllerBase
    {
        private readonly IDeviceCommunication _deviceCommunication;
        private readonly IDocumentService _documentService;
        private readonly SQLiteContext _sqliteContext;
        private readonly ILogger<StatusController> _logger;

        public StatusController(
            IDeviceCommunication deviceCommunication,
            IDocumentService documentService,
            SQLiteContext sqliteContext,
            ILogger<StatusController> logger)
        {
            _deviceCommunication = deviceCommunication;
            _documentService = documentService;
            _sqliteContext = sqliteContext;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<SystemStatus>> GetSystemStatus()
        {
            try
            {
                var status = new SystemStatus
                {
                    DatabaseConnection = await CheckDatabaseConnection(),
                    DeviceConnection = await CheckDeviceConnection(),
                    SAPConnection = await CheckSAPConnection(),
                    LastError = await GetLastError() ?? new ErrorLog
                    {
                        Severity = ErrorSeverity.Information,
                        Timestamp = DateTime.UtcNow
                    }
                };

                return Ok(status);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting system status");
                return StatusCode(500, new { error = "Failed to get system status" });
            }
        }

        private async Task<bool> CheckDatabaseConnection()
        {
            try
            {
                var connection = await _sqliteContext.GetConnection();
                return connection.State == System.Data.ConnectionState.Open;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Database connection check failed");
                return false;
            }
        }

        private async Task<bool> CheckDeviceConnection()
        {
            try
            {
                return await _deviceCommunication.Initialize();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Device connection check failed");
                return false;
            }
        }

        private async Task<bool> CheckSAPConnection()
        {
            try
            {
                _ = await _documentService.GetPendingDocuments();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SAP connection check failed");
                return false;
            }
        }

        private async Task<ErrorLog> GetLastError()
        {
            try
            {
                using var connection = await _sqliteContext.GetConnection();
                var errors = await connection.QueryAsync<ErrorLog>(
                    "SELECT * FROM ErrorLogs ORDER BY Timestamp DESC LIMIT 1"
                );
                return errors.FirstOrDefault();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get last error");
                return null;
            }
        }
    }

    public class SystemStatus
    {
        public bool DatabaseConnection { get; set; }
        public bool DeviceConnection { get; set; }
        public bool SAPConnection { get; set; }
        public ErrorLog LastError { get; set; }
    }
}
