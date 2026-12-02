using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace SAPS4HANA.TIMS.Launcher
{
    class Program
    {
        private static Process apiProcess;
        private static Process serviceProcess;
        private static readonly string installPath = @"C:\Program Files (x86)\SAPS4HANA.TIMS"; // Using the actual path from your screenshot

        static async Task Main(string[] args)
        {
            Console.Title = "LEYSCO FISCALIZATION APP";

            try
            {
                // Start API
                Console.WriteLine("Starting API...");
                string apiPath = Path.Combine(installPath, "API", "SAPS4HANA.TIMS.API.exe");
                apiProcess = Process.Start(new ProcessStartInfo
                {
                    FileName = apiPath,
                    WorkingDirectory = Path.GetDirectoryName(apiPath),
                    UseShellExecute = true
                });

                // Wait for API to initialize by checking the port
                await WaitForAPIStartupAsync();

                // Open browser
                Console.WriteLine("Opening dashboard...");
                Process.Start(new ProcessStartInfo
                {
                    FileName = "http://localhost:5000",
                    UseShellExecute = true
                });

                // Start Service
                Console.WriteLine("Starting service...");
                string servicePath = Path.Combine(installPath, "Service", "SAPS4HANA.TIMS.Service.exe");
                serviceProcess = Process.Start(new ProcessStartInfo
                {
                    FileName = servicePath,
                    WorkingDirectory = Path.GetDirectoryName(servicePath),
                    UseShellExecute = true
                });

                Console.WriteLine("All services started successfully!");
                Console.WriteLine("Press Ctrl+C to stop all services and exit.");

                // Handle Ctrl+C
                Console.CancelKeyPress += async (s, e) =>
                {
                    e.Cancel = true;
                    await StopServicesAsync();
                    Environment.Exit(0);
                };

                // Keep the application running
                await Task.Delay(-1);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
                await StopServicesAsync();
            }
        }

        private static async Task WaitForAPIStartupAsync()
        {
            Console.WriteLine("Waiting for API to initialize...");
            bool isApiReady = false;
            int attempts = 0;
            const int maxAttempts = 30; // 30 seconds timeout

            while (!isApiReady && attempts < maxAttempts)
            {
                try
                {
                    var client = new System.Net.Http.HttpClient();
                    var response = await client.GetAsync("http://localhost:5000");
                    if (response.IsSuccessStatusCode)
                    {
                        isApiReady = true;
                        Console.WriteLine("API is ready!");
                    }
                }
                catch
                {
                    await Task.Delay(1000);
                    attempts++;
                }
            }

            if (!isApiReady)
            {
                throw new Exception("API failed to start within the timeout period.");
            }
        }

        private static async Task StopServicesAsync()
        {
            try
            {
                Console.WriteLine("Stopping services...");

                if (serviceProcess?.HasExited == false)
                {
                    serviceProcess.Kill();
                    await Task.Delay(1000);
                    Console.WriteLine("Service stopped");
                }

                if (apiProcess?.HasExited == false)
                {
                    apiProcess.Kill();
                    await Task.Delay(1000);
                    Console.WriteLine("API stopped");
                }

                Console.WriteLine("All services stopped successfully");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error stopping services: {ex.Message}");
            }
        }
    }
}