// SAPS4HANA.TIMS.API/Controllers/ErrorLogController.cs
using Microsoft.AspNetCore.Mvc;
using SAPS4HANA.TIMS.Infrastructure.Data;
using SAPS4HANA.TIMS.Core.Models;
using Dapper;

namespace SAPS4HANA.TIMS.API.Controllers
{
    [ApiController]
    [Route("api/errorlog")]
    public class ErrorLogController : ControllerBase
    {
        private readonly SQLiteContext _sqliteContext;
        private readonly ILogger<ErrorLogController> _logger;

        public ErrorLogController(
            SQLiteContext sqliteContext,
            ILogger<ErrorLogController> logger)
        {
            _sqliteContext = sqliteContext;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<List<ErrorLog>>> GetErrors([FromQuery] int count = 100)
        {
            try
            {
                using var connection = await _sqliteContext.GetConnection();
                var errors = await connection.QueryAsync<ErrorLog>(
                    "SELECT * FROM ErrorLogs ORDER BY Timestamp DESC LIMIT @count",
                    new { count }
                );

                return Ok(errors.ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to fetch error logs");
                return StatusCode(500, new { error = "Failed to fetch error logs" });
            }
        }
    }
}