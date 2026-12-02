using Microsoft.Extensions.Options;
using SAPS4HANA.TIMS.Core.Enums;
using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.Models;
using SAPS4HANA.TIMS.Infrastructure.Data.Repositories;
using System.Collections.Concurrent;

namespace SAPS4HANA.TIMS.Service.Workers
{
    public class FiscalizationWorker : BackgroundService
    {
        private readonly IDeviceCommunication _deviceCommunication;
        private readonly IDocumentService _documentService;
        private readonly ILogger<FiscalizationWorker> _logger;
        private readonly IOptions<WorkerSettings> _settings;
        private readonly IQRCodeService _qrCodeService;
        private readonly ILogService _logService;
        private readonly ErrorLogRepository _errorRepository;
        private bool _isInitialized = false;
        private readonly CompletedDocumentRepository _CompletedDocumentRepository;
        private readonly IOptions<DTRSettings> _dtrSettings;

        public FiscalizationWorker(
            IDeviceCommunication deviceCommunication,
            IDocumentService documentService,
            ILogger<FiscalizationWorker> logger,
            IOptions<WorkerSettings> settings,
            IQRCodeService qrCodeService,
            ILogService logService,
            ErrorLogRepository errorRepository,
            CompletedDocumentRepository completedDocumentRepository,
            IOptions<DTRSettings> dtrSettings)
        {
            _deviceCommunication = deviceCommunication;
            _documentService = documentService;
            _logger = logger;
            _settings = settings;
            _qrCodeService = qrCodeService;
            _logService = logService;
            _errorRepository = errorRepository;
            _CompletedDocumentRepository = completedDocumentRepository;
            _dtrSettings = dtrSettings;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    try
                    {
                        // Check if fiscalization is enabled
                        if (_dtrSettings.Value.FiscalizationEnabled)
                        {
                            _logger.LogInformation("Fetching pending documents...");
                            var documents = await GetPendingDocuments();
                            _logger.LogInformation($"Found {documents?.Count ?? 0} pending documents.");

                            if (documents != null && documents.Any())
                            {
                                foreach (var document in documents)
                                {
                                    if (stoppingToken.IsCancellationRequested) break;

                                    if (document != null && !string.IsNullOrEmpty(document.DocNum))
                                    {
                                        _logger.LogInformation($"Starting processing for document {document.DocNum}");

                                        // Validate document
                                        var (isValid, validationError) = await ValidateDocumentAsync(document);
                                        if (!isValid)
                                        {
                                            _logger.LogWarning($"Document {document.DocNum} validation failed: {validationError}");
                                            var markFailedResult = await _documentService.MarkDocumentAsFailed(document.DocNum, validationError);
                                            if (!markFailedResult)
                                            {
                                                _logger.LogError($"Failed to mark document {document.DocNum} as failed in SAP. Stopping processing.");
                                                break;
                                            }
                                            continue;
                                        }

                                        // Process document
                                        var response = await _deviceCommunication.FiscalizeDocument(document);

                                        if (response.Success && !string.IsNullOrEmpty(response.FiscalSeal))
                                        {
                                            try
                                            {
                                                // Generate QR Code
                                                _logService.LogInformation($"Starting QR code generation for document {document.DocNum}");
                                                var qrResult = _qrCodeService.GenerateQRCode(response.FiscalSeal, document.DocNum);
                                                _logService.LogInformation($"Generated QR code for document {document.DocNum}");

                                                response.QRCodePath = qrResult.QRCodePath;
                                                document.QRCodeImage = qrResult.QRCodeImage;

                                                // Update SAP with success
                                                var updateResult = await _documentService.UpdateFiscalizationStatus(document.DocNum, response);
                                                if (!updateResult)
                                                {
                                                    _logger.LogError($"Failed to update fiscalization status for document {document.DocNum} in SAP. Stopping processing.");
                                                    break;
                                                }

                                                // If SAP update was successful, log to CompletedDocuments
                                                try
                                                {
                                                    await _CompletedDocumentRepository.LogCompletedDocument(
                                                        document.DocNum,
                                                        document.DocType,
                                                        response.CUIN,
                                                        response.CUSN,
                                                        response.FiscalSeal,
                                                        response.QRCodePath
                                                    );
                                                    _logger.LogInformation($"Document {document.DocNum} successfully processed and logged to completed documents");
                                                }
                                                catch (Exception logEx)
                                                {
                                                    _logger.LogError($"Failed to log completed document {document.DocNum} to local DB: {logEx.Message}");
                                                    // Continue processing as this is not critical
                                                }
                                            }
                                            catch (Exception ex)
                                            {
                                                _logger.LogError($"Failed to process successful fiscalization for {document.DocNum}", ex);
                                                var markFailedResult = await _documentService.MarkDocumentAsFailed(document.DocNum, ex.Message);
                                                if (!markFailedResult)
                                                {
                                                    _logger.LogError($"Failed to mark document {document.DocNum} as failed in SAP. Stopping processing.");
                                                    break;
                                                }
                                            }
                                        }
                                        else
                                        {
                                            _logger.LogWarning($"Document {document.DocNum} fiscalization failed: {response.ErrorMessage}");
                                            var markFailedResult = await _documentService.MarkDocumentAsFailed(document.DocNum, response.ErrorMessage);
                                            if (!markFailedResult)
                                            {
                                                _logger.LogError($"Failed to mark document {document.DocNum} as failed in SAP. Stopping processing.");
                                                break;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        else
                        {
                            _logger.LogInformation("Fiscalization is disabled. Skipping document processing.");
                        }

                        _logger.LogInformation($"Waiting {_settings.Value.PollIntervalMs}ms before next poll...");
                        await Task.Delay(_settings.Value.PollIntervalMs, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error in fiscalization worker loop");
                        await Task.Delay(_settings.Value.PollIntervalMs, stoppingToken);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Critical error in fiscalization worker. Service stopping.");
                throw;
            }
        }

        private async Task<(bool isValid, string error)> ValidateDocumentAsync(Document document)
        {
            if (document.Items == null || !document.Items.Any())
            {
                const string error = "Document has no items";
                await _errorRepository.LogDocumentError(
                    document.DocNum,
                    document.DocType,
                    error
                );
                return (false, error);
            }

            decimal cumulativeDocumentLineTotalAfterVatAfterDiscount = 0;
            decimal sapCumulativeGrossLineTotal = 0;

            foreach (var item in document.Items)
            {
                // Calculate line totals with VAT and discounts
                decimal quantity = Math.Round(item.Quantity, 2);
                decimal vatPercent = Math.Round(item.VatPercent, 2);
                decimal naturalPriceBeforeVatWithoutDiscount;

                if (item.DiscountPercent > 0)
                {
                    decimal newDiscountPercent = item.DiscountPercent % 1 == 0 && item.DiscountPercent <= 99
                        ? item.DiscountPercent
                        : 0;
                    naturalPriceBeforeVatWithoutDiscount = ((item.LineTotal / quantity * 100) / (100 - newDiscountPercent));
                }
                else
                {
                    naturalPriceBeforeVatWithoutDiscount = (item.LineTotal / quantity);
                }

                decimal naturalPriceAfterVatWithoutDiscount = naturalPriceBeforeVatWithoutDiscount * ((100 + vatPercent) / 100);
                decimal calculatedLineTotalAfterVatWithoutDiscount = (naturalPriceAfterVatWithoutDiscount * quantity);
                decimal calculatedLineTotalAfterVatAfterDiscount = calculatedLineTotalAfterVatWithoutDiscount;

                if (item.DiscountPercent > 0)
                {
                    calculatedLineTotalAfterVatAfterDiscount -= ((item.DiscountPercent / 100) * calculatedLineTotalAfterVatWithoutDiscount);
                }

                calculatedLineTotalAfterVatAfterDiscount = Math.Round(calculatedLineTotalAfterVatAfterDiscount, 2);
                cumulativeDocumentLineTotalAfterVatAfterDiscount += calculatedLineTotalAfterVatAfterDiscount;
                sapCumulativeGrossLineTotal += item.LineTotal + (item.LineTotal * (item.VatPercent / 100));

                // Validate HSCode requirements
                if (vatPercent != 16 && string.IsNullOrEmpty(item.HSCode))
                {
                    var error = $"HSCode required for Line {item.LineNum} with non-16% VAT";
                    await _errorRepository.LogDocumentError(
                        document.DocNum,
                        document.DocType,
                        error
                    );
                    return (false, error);
                }

                if (vatPercent == 16 && !string.IsNullOrEmpty(item.HSCode))
                {
                    var error = $"HSCode not allowed for Line {item.LineNum} with 16% VAT";
                    await _errorRepository.LogDocumentError(
                        document.DocNum,
                        document.DocType,
                        error
                    );
                    return (false, error);
                }
            }

            // Validate document totals
            if (Math.Round(cumulativeDocumentLineTotalAfterVatAfterDiscount, 2) != Math.Round(sapCumulativeGrossLineTotal, 2))
            {
                var error = $"Amount in SAP Footer DocTotal: {Math.Round(sapCumulativeGrossLineTotal, 2)} does not Equal to line by line calculated Total: {Math.Round(cumulativeDocumentLineTotalAfterVatAfterDiscount, 2)}. Consider reducing decimals in values like unit price, quantity or/and discount";
                await _errorRepository.LogDocumentError(
                    document.DocNum,
                    document.DocType,
                    error
                );
                return (false, error);
            }

            return (true, null);
        }

        private async Task<List<Document>> GetPendingDocuments()
        {
            return await _documentService.GetPendingDocuments();
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            if (_deviceCommunication is IAsyncDisposable asyncDisposable)
            {
                await asyncDisposable.DisposeAsync();
            }
            else if (_deviceCommunication is IDisposable disposable)
            {
                disposable.Dispose();
            }

            await base.StopAsync(cancellationToken);
        }
    }

    public class WorkerSettings
    {
        public int PollIntervalMs { get; set; } = 10000;
        public int MaxRetryAttempts { get; set; } = 1;
    }
}