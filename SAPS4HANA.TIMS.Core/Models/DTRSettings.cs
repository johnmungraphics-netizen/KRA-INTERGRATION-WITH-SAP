using System;
using SAPS4HANA.TIMS.Core.Interfaces; // Add this if ILogService and IDeviceCommunication are in this namespace
using SAPS4HANA.TIMS.Core.Models; // Add this if ErrorLog, Document, and FiscalResponse are in this namespace

namespace SAPS4HANA.TIMS.Core.Models
{
    public class DTRSettings
    {
        public ILogService LogService { get; set; }
        public IDeviceCommunication DeviceCommunication { get; set; }
        public ErrorLog ErrorLog { get; set; }
        public Document Document { get; set; }
        public FiscalResponse FiscalResponse { get; set; }
        public IDocumentService DocumentService { get; set; }

        public string QRCodesPath { get; set; } = @"C:\FBtemp\QRCodes";

        public bool FiscalizationEnabled { get; set; } = true; // New property





        public string TicketPath { get; set; } = @"C:\FBtemp\Ticket";
            public string SentPath { get; set; } = @"C:\FBtemp\Ticket\Sent";
            public string FailPath { get; set; } = @"C:\FBtemp\Ticket\Fail";
            public string TransactionDbPath { get; set; } = @"C:\FBtemp\DB\FbTransaction.db";
            public string TransactionDbConnectionString => $"Data Source={TransactionDbPath}";
            public int ResponseTimeoutSeconds { get; set; } = 30;
        }
    }

