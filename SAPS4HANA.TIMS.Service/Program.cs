using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.settings;
using SAPS4HANA.TIMS.Devices.Devices.DTR;
using SAPS4HANA.TIMS.Infrastructure.Data.Repositories;
using SAPS4HANA.TIMS.Infrastructure.Data;
using SAPS4HANA.TIMS.Infrastructure.Services;
using SAPS4HANA.TIMS.Service.Workers;
using System.Security.AccessControl;
using SAPS4HANA.TIMS.Core.Models;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;
using Serilog;
using SQLiteSettings = SAPS4HANA.TIMS.Infrastructure.Data.SQLiteSettings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace SAPS4HANA.TIMS.Service
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var configDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Leysco TIMS-SAP Integration"
            );
            var configPath = Path.Combine(configDir, "appsettings.api.json");

            // Ensure config directory exists
            if (!Directory.Exists(configDir))
            {
                Directory.CreateDirectory(configDir);
            }

            // Configure Serilog early in the application
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.Console()
                .WriteTo.File("logs/service-log-.txt", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            try
            {
                // Setup database directory first
                SetupDatabaseDirectory();

                var host = Host.CreateDefaultBuilder(args)
                    .UseWindowsService(options =>
                    {
                        options.ServiceName = "SAP S/4HANA TIMS Integration Service";
                    })
                    .ConfigureAppConfiguration((hostContext, config) =>
                    {
                        config.SetBasePath(Directory.GetCurrentDirectory())
                              .AddJsonFile(configPath, optional: false, reloadOnChange: true)  // Load shared config first (higher priority)
                              .AddJsonFile("appsettings.service.json", optional: false)        // Load service-specific config second
                              .AddEnvironmentVariables();
                    })
                    .ConfigureLogging((hostContext, logging) =>
                    {
                        logging.ClearProviders();
                        logging.AddSerilog(Log.Logger);
                    })
                    .ConfigureServices((hostContext, services) =>
                    {
                        // Configure SQLite settings
                        services.Configure<SQLiteSettings>(options =>
                        {
                            options.DatabasePath = Path.Combine(@"C:\FBtemp\DB", "ErrorLog.db");
                        });

                        // Configure SQLite context
                        services.AddTransient<SQLiteContext>();

                        // Register repositories
                        services.AddSingleton<ErrorLogRepository>();
                        services.AddSingleton<CompletedDocumentRepository>();

                        // Configure settings with change tracking
                        services.Configure<DTRSettings>(hostContext.Configuration.GetSection("DTRSettings"));
                        services.Configure<S4HanaSettings>(hostContext.Configuration.GetSection("S4Hana"));

                        // Register core services
                        services.AddSingleton<ILogService, LogService>();
                        services.AddSingleton<IQRCodeService, QRCodeService>();
                        services.AddSingleton<IDeviceCommunication, DTRCommunication>();
                        services.AddSingleton<IErrorTracker, ErrorTracker>();

                        // Configure HttpClient with retry policy
                        services.AddHttpClient<IDocumentService, DocumentService>(client =>
                        {
                            client.BaseAddress = null;
                            client.DefaultRequestHeaders.Clear();
                        })
                        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
                        {
                            ServerCertificateCustomValidationCallback = (sender, cert, chain, sslPolicyErrors) => true,
                            SslProtocols = System.Security.Authentication.SslProtocols.Tls12,
                            AllowAutoRedirect = false,
                            UseProxy = false
                        })
                        .AddPolicyHandler(GetRetryPolicy());

                        // Add fiscalization worker
                        services.AddHostedService<FiscalizationWorker>();

                        // Add configuration monitoring
                        services.AddHostedService<ConfigurationMonitoringService>();
                    })
                    .Build();

                await host.RunAsync();
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Application terminated unexpectedly");
                throw;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        private static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy()
        {
            return HttpPolicyExtensions
                .HandleTransientHttpError()
                .WaitAndRetryAsync(3, retryAttempt =>
                    TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
        }

        private static void SetupDatabaseDirectory()
        {
            try
            {
                var dbDirectory = @"C:\FBtemp\DB";

                if (!Directory.Exists(dbDirectory))
                {
                    Directory.CreateDirectory(dbDirectory);
                    Log.Information($"Created database directory: {dbDirectory}");
                }

                if (OperatingSystem.IsWindows())
                {
                    // Setup DB directory permissions
                    var directoryInfo = new DirectoryInfo(dbDirectory);
                    var securityRules = directoryInfo.GetAccessControl();
                    securityRules.AddAccessRule(
                        new FileSystemAccessRule(
                            "Users",
                            FileSystemRights.FullControl,
                            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                            PropagationFlags.None,
                            AccessControlType.Allow
                        )
                    );
                    directoryInfo.SetAccessControl(securityRules);

                    // Setup parent directory permissions
                    var parentDirectoryInfo = new DirectoryInfo(@"C:\FBtemp");
                    if (!parentDirectoryInfo.Exists)
                    {
                        parentDirectoryInfo.Create();
                        var parentSecurityRules = parentDirectoryInfo.GetAccessControl();
                        parentSecurityRules.AddAccessRule(
                            new FileSystemAccessRule(
                                "Users",
                                FileSystemRights.FullControl,
                                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                                PropagationFlags.None,
                                AccessControlType.Allow
                            )
                        );
                        parentDirectoryInfo.SetAccessControl(parentSecurityRules);
                    }

                    // Create DTR directories if they don't exist
                    var directories = new[]
                    {
                        @"C:\FBtemp\Ticket",
                        @"C:\FBtemp\Ticket\Sent",
                        @"C:\FBtemp\Ticket\Fail",
                        @"C:\FBtemp\QRCodes"
                    };

                    foreach (var dir in directories)
                    {
                        if (!Directory.Exists(dir))
                        {
                            Directory.CreateDirectory(dir);
                            var dirInfo = new DirectoryInfo(dir);
                            var dirSecurity = dirInfo.GetAccessControl();
                            dirSecurity.AddAccessRule(
                                new FileSystemAccessRule(
                                    "Users",
                                    FileSystemRights.FullControl,
                                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                                    PropagationFlags.None,
                                    AccessControlType.Allow
                                )
                            );
                            dirInfo.SetAccessControl(dirSecurity);
                            Log.Information($"Created and configured directory: {dir}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error setting up database directory");
                throw;
            }
        }
    }

    public class ConfigurationMonitoringService : IHostedService, IDisposable
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<ConfigurationMonitoringService> _logger;
        private readonly IOptionsMonitor<DTRSettings> _settings;
        private IDisposable _changeToken;
        private bool _lastKnownState;

        public ConfigurationMonitoringService(
            IConfiguration configuration,
            ILogger<ConfigurationMonitoringService> logger,
            IOptionsMonitor<DTRSettings> settings)
        {
            _configuration = configuration;
            _logger = logger;
            _settings = settings;
            _lastKnownState = settings.CurrentValue.FiscalizationEnabled;

            _changeToken = _settings.OnChange((settings, name) =>
            {
                var newState = settings.FiscalizationEnabled;
                if (newState != _lastKnownState)
                {
                    _logger.LogInformation("DTR Settings changed. Fiscalization is now {status}",
                        newState ? "enabled" : "disabled");
                    _lastKnownState = newState;
                }
            });
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Configuration monitoring service started. Initial fiscalization state: {state}",
                _lastKnownState ? "enabled" : "disabled");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Configuration monitoring service stopped");
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            _changeToken?.Dispose();
        }
    }
}