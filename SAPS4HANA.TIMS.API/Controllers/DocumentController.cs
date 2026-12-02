using Microsoft.AspNetCore.Mvc;
using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.Models;
using SAPS4HANA.TIMS.Infrastructure.Data.Repositories;
using SAPS4HANA.TIMS.Infrastructure.Services;

namespace SAPS4HANA.TIMS.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DocumentController : ControllerBase
    {
        private readonly IDocumentService _documentService;
        private readonly IDeviceCommunication _deviceCommunication;
        private readonly ILogger<DocumentController> _logger;
        private readonly ErrorLogRepository _errorRepository;
        private readonly CompletedDocumentRepository _CompletedDocumentRepository;

        public DocumentController(
            IDocumentService documentService,
            IDeviceCommunication deviceCommunication,
            ILogger<DocumentController> logger,
            ErrorLogRepository errorRepository,
            CompletedDocumentRepository completedDocumentRepository)
        {
            _documentService = documentService;
            _deviceCommunication = deviceCommunication;
            _logger = logger;
            _errorRepository = errorRepository;
            _CompletedDocumentRepository = completedDocumentRepository;
        }

        [HttpGet("errors")]
        public async Task<ActionResult<IEnumerable<object>>> GetErrorDocuments()
        {
            try
            {
                _logger.LogInformation("Fetching error documents");
                var errors = await _errorRepository.GetActiveErrors();

                var result = errors.Select(e => new
                {
                    docNum = e.DocNum,
                    docType = e.DocType,
                    errorMessage = e.ErrorMessage,
                    timestamp = e.Timestamp.ToString("o"),
                    isResolved = e.IsResolved,
                    severity = e.Severity
                }).ToList();  // Add ToList() here

                _logger.LogInformation($"Found {errors.Count} error documents");
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching error documents");
                return StatusCode(500, new { error = "Failed to fetch error documents" });
            }
        }

        [HttpGet("completed")]
        public async Task<ActionResult<object>> GetCompletedDocuments([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            try
            {
                _logger.LogInformation($"Fetching completed documents for page {page}");
                var (documents, totalCount) = await _CompletedDocumentRepository.GetCompletedDocuments(page, pageSize);

                var response = new
                {
                    documents = documents.Select(d => new
                    {
                        docNum = d.DocNum,
                        docType = d.DocType,
                        cuin = d.CUIN,
                        cusn = d.CUSN,
                        fiscalSeal = d.FiscalSeal,
                        qrCodePath = d.QRCodePath,
                        timestamp = d.Timestamp.ToString("o")
                    }).ToList(),  // Add ToList() here
                    totalCount = totalCount,
                    currentPage = page,
                    pageSize = pageSize,
                    totalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
                };

                _logger.LogInformation($"Found {documents.Count} completed documents for page {page}. Total: {totalCount}");
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching completed documents");
                return StatusCode(500, new { error = "Failed to fetch completed documents" });
            }
        }

        [HttpGet("pending")]
        public async Task<ActionResult<IEnumerable<object>>> GetPendingDocuments()
        {
            try
            {
                _logger.LogInformation("Fetching pending documents");
                var documents = await _documentService.GetPendingDocuments();

                var result = documents.Select(doc => new
                {
                    docNum = doc.DocNum,
                    docType = doc.DocType,
                    customerCode = doc.CustomerCode,
                    timestamp = DateTime.Now.ToString("o"),
                    items = doc.Items.Select(item => new
                    {
                        itemNo = item.LineNum,
                        material = item.Material,
                        description = item.Description,
                        quantity = item.Quantity,
                        unitPrice = item.UnitPrice
                    }).ToList()  // Add ToList() here
                }).ToList();  // Add ToList() here

                _logger.LogInformation($"Found {documents.Count} pending documents");
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching pending documents");
                return StatusCode(500, new { error = "Failed to fetch pending documents" });
            }
        }

        [HttpGet("{docNum}/status")]
        public async Task<ActionResult<DocumentStatus>> GetDocumentStatus(string docNum)
        {
            try
            {
                var response = await _deviceCommunication.GetFiscalizationStatus(docNum);
                if (response == null)
                    return NotFound(new { error = "Document not found" });
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching document status for {DocNum}", docNum);
                return StatusCode(500, new { error = "Failed to fetch document status" });
            }
        }

        [HttpDelete("{docNum}")]
        public async Task<IActionResult> DeleteDocument(string docNum)
        {
            try
            {
                _logger.LogInformation($"Starting retry process for document {docNum}");

                var sapResult = await _documentService.DeleteDocument(docNum);
                if (!sapResult)
                {
                    _logger.LogWarning($"Failed to delete document {docNum} from SAP");
                    return BadRequest(new { error = "Failed to delete document from SAP" });
                }

                var markResult = await _errorRepository.MarkAsResolved(docNum);
                if (!markResult)
                {
                    _logger.LogInformation($"Document {docNum} already resolved or not found in error log");
                    return Ok(new { message = $"Document {docNum} deleted from SAP but not found in error log" });
                }

                _logger.LogInformation($"Successfully processed document {docNum}");
                return Ok(new { message = $"Document {docNum} successfully deleted" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error processing retry for document {docNum}");
                return StatusCode(500, new { error = $"Failed to process retry request: {ex.Message}" });
            }
        }
    }
}