using Microsoft.Data.Sqlite;
using System.Text.RegularExpressions;
using System.Text;
using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.Models;
using SAPS4HANA.TIMS.Core.Enums;
using Microsoft.Extensions.Options;
using SAPS4HANA.TIMS.Infrastructure.Data;
using System.Data;
using SAPS4HANA.TIMS.Infrastructure.Data.Repositories;

namespace SAPS4HANA.TIMS.Devices.Devices.DTR
{
    public class DTRCommunication : IDeviceCommunication, IDisposable
    {
        private readonly DTRSettings _settings;
        private readonly ILogService _logService;
        private readonly IQRCodeService _qrCodeService;
        private readonly SQLiteContext _dbContext;
        private readonly int _maxWaitTimeSeconds = 30;
        private bool _disposed;
        private readonly ErrorLogRepository _errorRepository;

        public DTRCommunication(
            IOptions<DTRSettings> settings,
            ILogService logService,
            IQRCodeService qrCodeService,
            SQLiteContext dbContext,
            ErrorLogRepository errorRepository)
        {
            _settings = settings.Value;
            _logService = logService;
            _qrCodeService = qrCodeService;
            _dbContext = dbContext;
            _errorRepository = errorRepository;
        }

        public Task<bool> Initialize()
        {
            try
            {
                EnsureDirectoryExists(_settings.TicketPath);
                EnsureDirectoryExists(Path.Combine(_settings.TicketPath, "Sent"));
                EnsureDirectoryExists(Path.Combine(_settings.TicketPath, "Fail"));
                EnsureDirectoryExists(_settings.QRCodesPath);

                _logService.LogInformation("DTR Communication initialized successfully");
                return Task.FromResult(true);
            }
            catch (Exception ex)
            {
                _logService.LogError("Failed to initialize DTR communication", ex);
                return Task.FromResult(false);
            }
        }

        public async Task<FiscalResponse> FiscalizeDocument(Document document)
        {
            try
            {
                _logService.LogInformation($"Starting fiscalization for document {document.DocNum}");

                // Setup file paths
                var pcFileName = $"PC_{document.DocNum}.txt";  // This is what we write
                var pcFilePath = Path.Combine(_settings.TicketPath, pcFileName);
                var responseFileName = $"PC_{document.DocNum}.txt";  // This is what we look for in fail folder
                var sentResponseFileName = $"R_PC_{document.DocNum}.txt";  // This is what we look for in sent folder
                var sentResponsePath = Path.Combine(_settings.TicketPath, "Sent", sentResponseFileName);
                var failResponsePath = Path.Combine(_settings.TicketPath, "Fail", responseFileName);

                // Generate and write PC file
                var commandFile = await GenerateCommandFile(document);
                await File.WriteAllTextAsync(pcFilePath, commandFile, new UTF8Encoding(false));
                _logService.LogInformation($"Created command file: {pcFileName}");

                // Wait and actively check for response
                var startTime = DateTime.Now;
                var lastDbCheck = DateTime.MinValue;
                var dbCheckInterval = TimeSpan.FromSeconds(5);

                while ((DateTime.Now - startTime).TotalSeconds <= _maxWaitTimeSeconds)
                {
                    // Check database first
                    try
                    {
                        _logService.LogInformation($"Checking database for document {document.DocNum}");
                        var dbResponse = await ReadTransactionFromDTRDatabase(document.DocNum);
                        if (dbResponse != null && !string.IsNullOrEmpty(dbResponse.FiscalSeal))
                        {
                            _logService.LogInformation($"Successfully read response from DTR database for {document.DocNum}");
                            return dbResponse;
                        }
                    }
                    catch (SqliteException ex)
                    {
                        _logService.LogWarning($"Failed to read DTR database: {ex.Message}");
                    }

                    // Check Sent folder
                    _logService.LogInformation($"Checking sent folder for document {document.DocNum}");
                    if (File.Exists(sentResponsePath))
                    {
                        try
                        {
                            _logService.LogInformation($"Found response file in Sent folder: {sentResponsePath}");
                            var response = await ReadResponseFile(sentResponsePath);
                            if (response != null && !string.IsNullOrEmpty(response.FiscalSeal))
                            {
                                _logService.LogInformation($"Successfully read response file for {document.DocNum}");
                                return response;
                            }
                        }
                        catch (IOException ex)
                        {
                            _logService.LogWarning($"Failed to read response file: {ex.Message}");
                            await Task.Delay(500);
                            continue;
                        }
                    }

                    // Check Fail folder
                    _logService.LogInformation($"Checking fail folder for document {document.DocNum}");
                    if (File.Exists(failResponsePath))
                    {
                        try
                        {
                            _logService.LogInformation($"Found failure response file: {failResponsePath}");
                            var error = "DTR Device marked Document as Fail";
                            await _errorRepository.LogDocumentError(
                                document.DocNum,
                                document.DocumentType.ToString(),
                                error
                            );
                            _logService.LogInformation($"Found failure response file: {failResponsePath}");
                            var errorMessage = await File.ReadAllTextAsync(failResponsePath);
                            //_logService.LogWarning($"Document {document.DocNum} markes as fail by DTR Devicefailed");
                            return new FiscalResponse
                            {
                                Success = false,
                                Vbeln = document.DocNum,
                                Status = "2",
                                ErrorMessage = "DTR Device marked Document as Fail",
                                ResponseTime = DateTime.Now
                            };
                        }
                        catch (IOException ex)
                        {
                            _logService.LogWarning($"Failed to read failure file: {ex.Message}");
                            await Task.Delay(500);
                            continue;
                        }
                    }

                    /* // Check Fail folder
                     if (File.Exists(failResponsePath))
                     {
                         _logService.LogInformation($"Found failure response file: {failResponsePath}");
                         var errorMessage = await File.ReadAllTextAsync(failResponsePath);
                         return new FiscalResponse
                         {
                             Success = false,
                             Vbeln = document.DocNum,
                             Status = "2",
                             ErrorMessage = "DTR Device marked Document as Fail",
                             ResponseTime = DateTime.Now
                         };
                     }
                    */
                    // Check database periodically
                    if (DateTime.Now - lastDbCheck >= dbCheckInterval)
                    {
                        try
                        {
                            var dbResponse = await ReadTransactionFromDTRDatabase(document.DocNum);
                            if (dbResponse != null && !string.IsNullOrEmpty(dbResponse.FiscalSeal))
                            {
                                _logService.LogInformation($"Successfully read response from DTR database for {document.DocNum}");
                                return dbResponse;
                            }
                            lastDbCheck = DateTime.Now;
                        }
                        catch (SqliteException ex)
                        {
                            _logService.LogWarning($"Failed to read DTR database: {ex.Message}");
                        }
                    }

                    await Task.Delay(1000);
                    _logService.LogInformation($"Waiting for response... Time elapsed: {(DateTime.Now - startTime).TotalSeconds:F1}s");
                }

                // Timeout occurred
                var timeoutMessage = $"Timeout waiting for DTR response for document {document.DocNum}";
                _logService.LogError(timeoutMessage);
                return new FiscalResponse
                {
                    Success = false,
                    Vbeln = document.DocNum,
                    Status = "2",
                    ErrorMessage = "DTR device timeout",
                    ResponseTime = DateTime.Now
                };
            }
            catch (Exception ex)
            {
                _logService.LogError($"Failed to fiscalize document {document.DocNum}", ex);
                return new FiscalResponse
                {
                    Success = false,
                    Vbeln = document.DocNum,
                    Status = "2",
                    ErrorMessage = ex.Message,
                    ResponseTime = DateTime.Now
                };
            }
        }

        private async Task<FiscalResponse> ReadTransactionFromDTRDatabase(string docNum)
        {
            string cs = $"Data Source={_settings.TransactionDbPath}";
            using (var conn = new SqliteConnection(cs))
            {
                await conn.OpenAsync();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = $"SELECT Date,TsNum,ControlCode,SerialNumber,QrCode FROM fb_transaction WHERE TsNum='{docNum}'";

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            string dateStr = reader.GetString(0);
                            DateTime date;

                            if (!DateTime.TryParseExact(dateStr,
                                new[] { "dd/MM/yyyy HH:mm", "MM/dd/yyyy HH:mm" },
                                System.Globalization.CultureInfo.InvariantCulture,
                                System.Globalization.DateTimeStyles.None,
                                out date))
                            {
                                date = DateTime.Now.AddSeconds(-1);
                            }

                            if (date.Date != DateTime.Now.Date)
                                date = DateTime.Now.AddSeconds(-1);

                            var tsnum = reader.GetString(1);
                            var controlCode = reader.GetString(2);
                            var serialNumber = reader.GetString(3);
                            var fiscalSeal = reader.GetString(4);

                            try
                            {
                                return new FiscalResponse
                                {
                                    Success = true,
                                    CUIN = controlCode,
                                    CUSN = serialNumber,
                                    FiscalSeal = fiscalSeal,
                                    Status = "1",
                                    ResponseTime = date
                                };
                            }
                            catch (Exception ex)
                            {
                                _logService.LogError($"Failed to generate QR code for document {docNum}", ex);
                                return new FiscalResponse
                                {
                                    Success = true,
                                    CUIN = controlCode,
                                    CUSN = serialNumber,
                                    FiscalSeal = fiscalSeal,
                                    Status = "1",
                                    ResponseTime = date
                                };
                            }
                        }
                    }
                }
            }
            return null;
        }

        private async Task<FiscalResponse> ReadResponseFile(string filePath)
        {
            await Task.Delay(1000); // Wait for file to be fully written

            string content = string.Empty;
            int retryCount = 0;
            const int maxRetries = 3;

            while (retryCount < maxRetries)
            {
                try
                {
                    using (var stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var reader = new StreamReader(stream))
                    {
                        content = await reader.ReadToEndAsync();
                    }
                    // If we successfully read the file, break the loop
                    if (!string.IsNullOrEmpty(content))
                    {
                        break;
                    }
                }
                catch (IOException)
                {
                    retryCount++;
                    if (retryCount == maxRetries)
                        throw;
                    await Task.Delay(500 * retryCount);
                }
            }

            // If we couldn't read the content after all retries, return null
            if (string.IsNullOrEmpty(content))
            {
                _logService.LogWarning($"Unable to read content from file: {filePath}");
                return null;
            }

            var lines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            string cuin = null;
            string fiscalSealContent = null;
            string serialNumber = null;
            string docNum = Path.GetFileName(filePath).Replace("R_PC_", "").Replace(".txt", "");

            foreach (var line in lines)
            {
                var cleanLine = line.Trim()
                    .Replace("\u0011", "")
                    .TrimEnd('|')
                    .Trim('-')
                    .Trim();

                if (cleanLine.Contains("CUIN"))
                {
                    cuin = cleanLine.Split(':')[1].Trim();
                    _logService.LogInformation($"Found CUIN: {cuin}");
                }
                else if (cleanLine.Contains("CUSN"))
                {
                    serialNumber = cleanLine.Split(':')[1].Trim();
                    _logService.LogInformation($"Found CUSN: {serialNumber}");
                }
                else if (cleanLine.StartsWith("https"))
                {
                    fiscalSealContent = cleanLine.Trim();
                    _logService.LogInformation($"Found fiscal seal URL: {fiscalSealContent}");
                }
            }

            if (!string.IsNullOrEmpty(fiscalSealContent))
            {
                try
                {
                    _logService.LogInformation($"Starting QR code generation for document {docNum}");
                    var qrResult = _qrCodeService.GenerateQRCode(fiscalSealContent, docNum);
                    _logService.LogInformation($"Generated QR code for document {docNum}");

                    return new FiscalResponse
                    {
                        Success = true,
                        CUIN = cuin,
                        CUSN = serialNumber,
                        FiscalSeal = fiscalSealContent,
                        QRCodePath = qrResult.QRCodePath,
                        Status = "1",
                        ResponseTime = DateTime.Now
                    };
                }
                catch (Exception ex)
                {
                    _logService.LogError($"Failed to generate QR code for document {docNum}", ex);
                    return new FiscalResponse
                    {
                        Success = true,
                        CUIN = cuin,
                        CUSN = serialNumber,
                        FiscalSeal = fiscalSealContent,
                        Status = "1",
                        ResponseTime = DateTime.Now
                    };
                }
            }

            return null;
        }

        private async Task<string> GenerateCommandFile(Document document)
        {
            var sb = new StringBuilder();

            // Handle Credit Note
            if (document.DocumentType == DocumentType.CreditNote)
            {
                if (string.IsNullOrEmpty(document.BaseCUIN))
                {
                    var error = "Credit note must reference base invoice CUIN";
                    await _errorRepository.LogDocumentError(
                        document.DocNum,
                        document.DocumentType.ToString(),
                        error
                    );
                    throw new InvalidOperationException(error);
                }
                sb.AppendLine($"\"{document.BaseCUIN}\"@\"{document.DocNum}\"@3j");
            }
            else
            {
                sb.AppendLine($"\"{document.DocNum}\"@1j");
            }

            // Write Tax ID
            if (!string.IsNullOrEmpty(document.CustomerPIN) && document.CustomerPIN.Length >= 11)
            {
                sb.AppendLine($"\"{document.CustomerPIN.ToUpper()}\"@39F");
            }

            decimal cumulativeDocumentLineTotalaftervatwithoutdiscount = 0;
            decimal cumulativeDocumentLineTotalbeforevatwithoutdiscount = 0;
            decimal cumulativeDocumentLineTotalaftervatafterdiscount = 0;
            decimal cumulativeDocumentvatLineTotalaftervatafterdiscount = 0;
            decimal cumulativeDocumentLineTotalbeforevatafterdiscount = 0;
            decimal sapcumulativegrosslinetotal = 0;

            // Process each line item
            foreach (var item in document.Items)
            {
                if (item.LineTotal < 1)
                {

                    var error = $"Line total amount for Line:{document.Items.ToList().IndexOf(item) + 1} is less than One(1), the line won't be posted to KRA";
                    await _errorRepository.LogDocumentError(
                        document.DocNum,
                        document.DocumentType.ToString(),
                        error
                    );

                    _logService.LogInformation($"Fiscalizing Message for Doc Num {document.DocNum}: Line total amount for Line:{document.Items.ToList().IndexOf(item) + 1} is less than One(1), the line won't be posted to KRA");
                    continue;
                }

                // VAT Validation
                if (item.VatPercent != 16 && string.IsNullOrEmpty(item.HSCode))
                {

                    var error = $"Fiscalizing failed for Doc Num {document.DocNum}\n:You must define HSCode for Line Num {document.Items.ToList().IndexOf(item) + 1}; The VAT defined is not the General rate of 16%";
                    await _errorRepository.LogDocumentError(
                        document.DocNum,
                        document.DocumentType.ToString(),
                        error
                    );

                    throw new Exception($"Fiscalizing failed for Doc Num {document.DocNum}\n:You must define HSCode for Line Num {document.Items.ToList().IndexOf(item) + 1}; The VAT defined is not the General rate of 16%");
                }
                else if (item.VatPercent == 16 && !string.IsNullOrEmpty(item.HSCode))
                {
                    var error = $"Fiscalizing failed for Doc Num {document.DocNum}\n: HSCode {item.HSCode} for Line Num {document.Items.ToList().IndexOf(item) + 1} is defined; The VAT Defined should not be 16%";
                    await _errorRepository.LogDocumentError(
                        document.DocNum,
                        document.DocumentType.ToString(),
                        error
                    );

                    throw new Exception($"Fiscalizing failed for Doc Num {document.DocNum}\n: HSCode {item.HSCode} for Line Num {document.Items.ToList().IndexOf(item) + 1} is defined; The VAT Defined should not be 16%");
                }

                var itemdesc = SanitizeDescription(item.Description);
                decimal quantity = item.Quantity == 0 ? 1 : item.Quantity;
                quantity = Math.Round(quantity, 2); // Round off as per UsingKRA01
                string quantitys = FormatNumber(quantity);

                decimal naturalpricebeforevatwithoutdiscount = 0;
                decimal naturalrpiceaftevatwithoutdiscount = 0;
                decimal naturalpricebeforevatafterdiscount = 0;
                decimal naturalpriceaftervatafterdiscount = 0;
                decimal newdiscountpercent = 0;

                // Handle discount exactly like UsingKRA01
                if (item.DiscountPercent > 0)
                {
                    newdiscountpercent = item.DiscountPercent % 1 == 0 && item.DiscountPercent <= 99 ?
                                        item.DiscountPercent : 0;
                    naturalpricebeforevatwithoutdiscount = ((item.LineTotal / quantity * 100) /
                                                           (100 - newdiscountpercent));
                }
                else
                {
                    naturalpricebeforevatwithoutdiscount = (item.LineTotal / quantity);
                }

                naturalrpiceaftevatwithoutdiscount = naturalpricebeforevatwithoutdiscount *
                                                    ((100 + item.VatPercent) / 100);
                naturalrpiceaftevatwithoutdiscount = Math.Round(naturalrpiceaftevatwithoutdiscount, 2);

                naturalpricebeforevatafterdiscount = item.LineTotal / quantity;
                naturalpriceaftervatafterdiscount = naturalrpiceaftevatwithoutdiscount -
                                                   ((newdiscountpercent / 100) * naturalrpiceaftevatwithoutdiscount);

                // Calculate line totals
                decimal calculatedlinetotalbeforevatwithoutdiscount = naturalpricebeforevatwithoutdiscount * quantity;
                decimal calculatedlinetotalbeforevatafterdiscount = naturalpricebeforevatafterdiscount * quantity;
                decimal calculatedlinetotalaftervatwithoutdiscount = naturalrpiceaftevatwithoutdiscount * quantity;
                decimal calculatedlinetotalaftervatafterdiscount = calculatedlinetotalaftervatwithoutdiscount -
                                                                  ((newdiscountpercent / 100) * calculatedlinetotalaftervatwithoutdiscount);
                decimal calculatedvatlinetotalaftervatafterdiscount = calculatedlinetotalbeforevatafterdiscount *
                                                                     (item.VatPercent / 100);

                // Update cumulative totals
                calculatedlinetotalaftervatafterdiscount = Math.Round(calculatedlinetotalaftervatafterdiscount, 2);
                cumulativeDocumentLineTotalaftervatwithoutdiscount += calculatedlinetotalaftervatwithoutdiscount;
                cumulativeDocumentLineTotalbeforevatwithoutdiscount += calculatedlinetotalbeforevatwithoutdiscount;
                cumulativeDocumentLineTotalbeforevatafterdiscount += calculatedlinetotalbeforevatafterdiscount;
                cumulativeDocumentLineTotalaftervatafterdiscount += calculatedlinetotalaftervatafterdiscount;
                cumulativeDocumentvatLineTotalaftervatafterdiscount += calculatedvatlinetotalaftervatafterdiscount;
                sapcumulativegrosslinetotal += item.LineTotal;

                // Write line items
                if (!string.IsNullOrEmpty(item.HSCode))
                {
                    sb.AppendLine($"\"{itemdesc}\"@{quantitys}*{FormatNumber(naturalrpiceaftevatwithoutdiscount)}H\"{item.HSCode.Replace(".", "")}\"@P");
                }
                else
                {
                    sb.AppendLine($"\"{itemdesc}\"@{quantitys}*{FormatNumber(naturalrpiceaftevatwithoutdiscount)}H1R");
                }

                if (newdiscountpercent > 0)
                {
                    sb.AppendLine($"\"Discount\"@{FormatNumber(newdiscountpercent)}*1M");
                }
            }

            decimal doctotaltopost = Math.Round(sapcumulativegrosslinetotal, 2);
            sb.AppendLine($"{FormatNumber(doctotaltopost)}H0T");
            sb.AppendLine($"{FormatNumber(doctotaltopost)}H1T");
            sb.AppendLine("S");
            sb.AppendLine("1J");

            return sb.ToString();
        }

        public async Task<FiscalResponse> GetFiscalizationStatus(string documentNumber)
        {
            try
            {
                _logService.LogInformation($"Checking fiscalization status for document {documentNumber}");

                // Check fail folder first
                var responseFileName = $"R_PC_{documentNumber}.txt";
                var failResponsePath = Path.Combine(_settings.TicketPath, "Fail", responseFileName);
                var sentResponsePath = Path.Combine(_settings.TicketPath, "Sent", responseFileName);

                if (File.Exists(failResponsePath))
                {
                    _logService.LogInformation($"Found failure response for document {documentNumber}");
                    var errorMessage = await File.ReadAllTextAsync(failResponsePath);
                    return new FiscalResponse
                    {
                        Success = false,
                        Vbeln = documentNumber,
                        Status = "2",
                        ErrorMessage = "DTR Device marked Document as Fail",
                        ResponseTime = DateTime.Now
                    };
                }

                // Then check database
                var dbResponse = await ReadTransactionFromDTRDatabase(documentNumber);
                if (dbResponse != null)
                {
                    _logService.LogInformation($"Found database response for document {documentNumber}");
                    return dbResponse;
                }

                if (File.Exists(sentResponsePath))
                {
                    return await ReadResponseFile(sentResponsePath);
                }

                if (File.Exists(failResponsePath))
                {
                    var errorMessage = await File.ReadAllTextAsync(failResponsePath);
                    return new FiscalResponse
                    {
                        Success = false,
                        Vbeln = documentNumber,
                        Status = "2",
                        ErrorMessage = "DTR Device marked Document as Fail",
                        ResponseTime = DateTime.Now
                    };
                }

                return null;
            }
            catch (Exception ex)
            {
                _logService.LogError($"Error getting fiscalization status for document {documentNumber}", ex);
                return null;
            }
        }

        private string FormatNumber(decimal value)
        {
            return string.Format("{0:0.00}", Math.Round(value, 2)).Replace(".", "");
        }

        private decimal GetUnitPriceWithVAT(DocumentItem item)
        {
            decimal naturalpricebeforevatwithoutdiscount;

            if (item.DiscountPercent > 0)
            {
                naturalpricebeforevatwithoutdiscount = ((item.LineTotal / item.Quantity * 100) / (100 - item.DiscountPercent));
            }
            else
            {
                naturalpricebeforevatwithoutdiscount = (item.LineTotal / item.Quantity);
            }

            decimal naturalrpiceaftevatwithoutdiscount = naturalpricebeforevatwithoutdiscount * ((100 + item.VatPercent) / 100);

            return naturalrpiceaftevatwithoutdiscount;
        }

        private string SanitizeDescription(string description)
        {
            if (string.IsNullOrEmpty(description)) return "Description";
            var sanitized = Regex.Replace(description, @"[^a-zA-Z0-9()/\s]", "");
            return sanitized.Length > 20 ? sanitized.Substring(0, 20) : sanitized;
        }

        private void EnsureDirectoryExists(string path)
        {
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
                _logService.LogInformation($"Created directory: {path}");
            }
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
            }
        }
    }
}