// SAPS4HANA.TIMS.Infrastructure/Services/ErrorTracker.cs
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.Models;

namespace SAPS4HANA.TIMS.Infrastructure.Services
{
    public class ErrorTracker : IErrorTracker
    {
        private static readonly ConcurrentBag<ErrorDocument> _documentErrors = new ConcurrentBag<ErrorDocument>();
        private readonly ILogger<ErrorTracker> _logger;

        public ErrorTracker(ILogger<ErrorTracker> logger)
        {
            _logger = logger;
        }

        public void AddDocumentError(string docNum, string docType, string errorMessage)
        {
            _logger.LogInformation($"Adding error for document: {docNum}, Type: {docType}, Error: {errorMessage}");

            // Remove any existing error for this document
            var existing = _documentErrors.Where(x => x.DocNum == docNum).ToList();
            foreach (var err in existing)
            {
                _documentErrors.TryTake(out _);
                _logger.LogInformation($"Removed existing error for document {docNum}");
            }

            // Add new error
            var errorDoc = new ErrorDocument
            {
                DocNum = docNum,
                DocType = docType == "IN" ? "Invoice" : "Credit Note", // Convert to friendly names
                ErrorMessage = errorMessage,
                Timestamp = DateTime.Now
            };
            _documentErrors.Add(errorDoc);
            _logger.LogInformation($"Added new error. Current error count: {_documentErrors.Count}");
        }

        public IEnumerable<ErrorDocument> GetErrors()
        {
            var errors = _documentErrors.ToList();
            _logger.LogInformation($"Returning {errors.Count} errors");
            foreach (var error in errors)
            {
                _logger.LogInformation($"Error: DocNum={error.DocNum}, Type={error.DocType}, Message={error.ErrorMessage}");
            }
            return errors;
        }
    }
}