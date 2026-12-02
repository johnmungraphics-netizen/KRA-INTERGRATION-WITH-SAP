using Microsoft.OpenApi.Models;
using SAPS4HANA.TIMS.Core.Interfaces;
using SAPS4HANA.TIMS.Core.settings;
using SAPS4HANA.TIMS.Devices.Devices.DTR;
using SAPS4HANA.TIMS.Infrastructure.Data.Repositories;
using SAPS4HANA.TIMS.Infrastructure.Data;
using SAPS4HANA.TIMS.Infrastructure.Services;
using SAPS4HANA.TIMS.Core.Models;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;
using Serilog;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day)
    .CreateBootstrapLogger();

builder.Host.UseSerilog();

// Configure configuration sources with explicit paths and priority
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

// Create default configuration if it doesn't exist
if (!System.IO.File.Exists(configPath))
{
    var defaultConfig = new
    {
        DTRSettings = new
        {
            QRCodesPath = @"C:\FBtemp\QRCodes",
            TicketPath = @"C:\FBtemp\Ticket",
            SentPath = @"C:\FBtemp\Ticket\Sent",
            FailPath = @"C:\FBtemp\Ticket\Fail",
            TransactionDbPath = @"C:\FBtemp\DB\FbTransaction.db",
            FiscalizationEnabled = false,  // Default to disabled
            ResponseTimeoutSeconds = 30
        },
        S4Hana = new
        {
            BaseUrl = "https://172.17.22.33:44300",
            DocumentsEndpoint = "/ZREST_FISCAL/FISCAL",
            Username = "LE_ALEX",
            Password = "Leysco@2025",
            SapClient = "110",
            FromDate = "20250101",
            ToDate = "20250304"
        }
    };

    System.IO.File.WriteAllText(
        configPath,
        System.Text.Json.JsonSerializer.Serialize(defaultConfig, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        })
    );
}

// Configure builder configuration with priority
builder.Configuration
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.api.json", optional: true, reloadOnChange: true)  // Lower priority
    .AddJsonFile(configPath, optional: false, reloadOnChange: true)  // Higher priority - will override project settings
    .AddEnvironmentVariables();

builder.Services.AddHealthChecks();

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressModelStateInvalidFilter = true;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SAP S/4HANA TIMS API",
        Version = "v1",
        Description = "API for SAP S/4HANA TIMS Integration"
    });
});

// Configure CORS
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders("Content-Disposition")
              .SetIsOriginAllowed(origin => true)
              .AllowCredentials();
    });
});

// Configure SQLite with error handling
builder.Services.AddTransient<SQLiteContext>((serviceProvider) =>
{
    try
    {
        var context = new SQLiteContext(
            serviceProvider.GetRequiredService<IOptions<SAPS4HANA.TIMS.Infrastructure.Data.SQLiteSettings>>(),
            serviceProvider.GetRequiredService<ILogger<SQLiteContext>>()
        );
        context.InitializeDatabase();
        return context;
    }
    catch (Exception ex)
    {
        serviceProvider.GetRequiredService<ILogger<SQLiteContext>>()
            .LogError(ex, "Error initializing database");
        throw;
    }
});

builder.Services.Configure<SAPS4HANA.TIMS.Infrastructure.Data.SQLiteSettings>(options =>
{
    options.DatabasePath = @"C:\FBtemp\DB\ErrorLog.db";
});

builder.Services.AddSingleton<ErrorLogRepository>();
builder.Services.AddSingleton<CompletedDocumentRepository>();

// Configure DTR and S4Hana settings with monitoring
builder.Services.Configure<DTRSettings>(builder.Configuration.GetSection("DTRSettings"));
builder.Services.Configure<S4HanaSettings>(builder.Configuration.GetSection("S4Hana"));

// Add configuration monitoring
builder.Services.AddHostedService<ConfigurationMonitoringService>();

void EnsureDirectoriesExist(DTRSettings settings)
{
    Directory.CreateDirectory(settings.QRCodesPath);
    Directory.CreateDirectory(settings.TicketPath);
    Directory.CreateDirectory(settings.SentPath);
    Directory.CreateDirectory(settings.FailPath);
}

// Use the EnsureDirectoriesExist method after configuration
builder.Services.PostConfigure<DTRSettings>(settings =>
{
    EnsureDirectoriesExist(settings);
});

// Register services
builder.Services.AddSingleton<ILogService, LogService>();
builder.Services.AddSingleton<IQRCodeService, QRCodeService>();
builder.Services.AddSingleton<IErrorTracker, ErrorTracker>();
builder.Services.AddSingleton<IDeviceCommunication, DTRCommunication>();

// Configure HttpClient with retry policy
builder.Services.AddHttpClient<IDocumentService, DocumentService>(client =>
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

static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy()
{
    return HttpPolicyExtensions
        .HandleTransientHttpError()
        .WaitAndRetryAsync(3, retryAttempt =>
            TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
}

// Add logging
builder.Services.AddLogging(logging =>
{
    logging.ClearProviders();
    logging.AddConsole();
    logging.AddDebug();
    logging.AddEventSourceLogger();
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "SAP S/4HANA TIMS API V1");
        c.RoutePrefix = "swagger";
    });
    app.UseDeveloperExceptionPage();
}

// Add security headers
app.Use(async (context, next) =>
{
    context.Response.Headers.Add("X-Content-Type-Options", "nosniff");
    context.Response.Headers.Add("X-Frame-Options", "DENY");
    context.Response.Headers.Add("X-XSS-Protection", "1; mode=block");
    await next();
});

// Global error handler
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        context.Response.StatusCode = 500;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            error = "An error occurred while processing your request",
            details = app.Environment.IsDevelopment() ? ex.ToString() : null
        });

        Log.Error(ex, "An unhandled exception occurred");
    }
});

app.UseRouting();
app.UseCors();
app.UseAuthorization();

// Health checks
app.UseHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description
            })
        });
    }
});

// Setup default static files
var frontendPath = Path.Combine(@"C:\Program Files (x86)\SAPS4HANA.TIMS\Frontend");
if (Directory.Exists(frontendPath))
{
    app.UseDefaultFiles(new DefaultFilesOptions
    {
        DefaultFileNames = new List<string> { "index.html" }
    });

    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(frontendPath),
        RequestPath = ""
    });

    app.MapFallbackToFile("index.html", new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(frontendPath)
    });

    Log.Information($"Frontend directory found and configured at: {frontendPath}");
}
else
{
    Log.Error($"Frontend directory not found at: {frontendPath}");
}

app.MapControllers();

// Ensure running on port 5000
app.Urls.Clear();
app.Urls.Add("http://localhost:5000");

app.Logger.LogInformation("Application starting...");

try
{
    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

// Configuration Monitoring Service
public class ConfigurationMonitoringService : IHostedService, IDisposable
{
    private readonly ILogger<ConfigurationMonitoringService> _logger;
    private readonly IOptionsMonitor<DTRSettings> _settings;
    private IDisposable _changeToken;
    private bool _lastKnownState;

    public ConfigurationMonitoringService(
        ILogger<ConfigurationMonitoringService> logger,
        IOptionsMonitor<DTRSettings> settings)
    {
        _logger = logger;
        _settings = settings;
        _lastKnownState = settings.CurrentValue.FiscalizationEnabled;

        // Monitor for changes in settings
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