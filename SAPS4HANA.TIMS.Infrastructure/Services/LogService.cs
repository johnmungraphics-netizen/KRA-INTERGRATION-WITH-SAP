using Microsoft.Extensions.Logging;
using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.Models;
using SAPS4HANA.TIMS.Infrastructure.Data.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// SAPS4HANA.TIMS.Infrastructure/Services/LogService.cs
namespace SAPS4HANA.TIMS.Infrastructure.Services
{
    public class LogService : ILogService
    {
        private readonly ErrorLogRepository _errorLogRepository;
        private readonly ILogger<LogService> _logger;

        public LogService(
            ErrorLogRepository errorLogRepository,
            ILogger<LogService> logger)
        {
            _errorLogRepository = errorLogRepository;
            _logger = logger;
        }

        public void LogInformation(string message)
        {
            _logger.LogInformation(message);
            /*
            LogToDatabase(message, null, ErrorSeverity.Information);
            */
        }

        public void LogWarning(string message)
        {
            _logger.LogWarning(message);
            /*
            LogToDatabase(message, null, ErrorSeverity.Warning);
            */
        }

        public void LogError(string message, Exception ex = null)
        {
            _logger.LogError(ex, message);
            /*
            LogToDatabase(message, ex?.StackTrace, ErrorSeverity.Error);
            */
        }

        public async Task<List<ErrorLog>> GetRecentErrors(int count = 100)
        {
            return await _errorLogRepository.GetRecentErrors(count);
        }

        /*
        private void LogToDatabase(string message, string stackTrace, ErrorSeverity severity)
        {
            try
            {
                var error = new ErrorLog
                {
                    Timestamp = DateTime.UtcNow,
                    Message = message,
                    StackTrace = stackTrace,
                    Severity = severity
                };

                var match = Regex.Match(message, @"Doc(?:ument)? (?:Num(?:ber)?)? ?[:#]? ?(\w+)");
                if (match.Success)
                {
                    error.DocNum = match.Groups[1].Value;
                }

                _errorLogRepository.LogError(error).Wait();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to write to error log database");
            }
        }
        */
    }
}
