using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SAPS4HANA.TIMS.Launcher
{
    public partial class LauncherForm : Form
    {
        private NotifyIcon trayIcon;
        private Process apiProcess;
        private Process serviceProcess;
        private readonly string installPath;
        private bool isStarting = false;
        private Timer healthCheckTimer;

        public LauncherForm()
        {
            InitializeComponent();
            installPath = Path.GetDirectoryName(Application.ExecutablePath);
            SetupTrayIcon();
            SetupHealthCheck();

            // Set form properties for console-like appearance
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.ShowInTaskbar = true;
            this.WindowState = FormWindowState.Normal;
            this.Text = "LEYSCO FISCALIZATION APP";

            // Add a TextBox to simulate console output
            TextBox consoleOutput = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                Dock = DockStyle.Fill,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.Black,
                ForeColor = Color.White,
                Font = new Font("Consolas", 10)
            };
            this.Controls.Add(consoleOutput);
        }

        private void SetupHealthCheck()
        {
            healthCheckTimer = new Timer();
            healthCheckTimer.Interval = 5000;
            healthCheckTimer.Tick += HealthCheck_Tick;
            healthCheckTimer.Start();
        }

        private void HealthCheck_Tick(object sender, EventArgs e)
        {
            if (!isStarting)
            {
                bool apiRunning = apiProcess != null && !apiProcess.HasExited;
                bool serviceRunning = serviceProcess != null && !serviceProcess.HasExited;

                UpdateIcon(apiRunning && serviceRunning);

                if (!apiRunning || !serviceRunning)
                {
                    LogToConsole("Warning: One or more services have stopped.");
                    trayIcon.ShowBalloonTip(3000, "Service Status",
                        "One or more services have stopped. Click to restart.",
                        ToolTipIcon.Warning);
                }
            }
        }

        private void UpdateIcon(bool running)
        {
            if (running)
            {
                this.Icon = SystemIcons.Application;
                trayIcon.Icon = SystemIcons.Application;
            }
            else
            {
                this.Icon = SystemIcons.Error;
                trayIcon.Icon = SystemIcons.Error;
            }
        }

        private void LogToConsole(string message)
        {
            if (this.Controls[0] is TextBox consoleOutput)
            {
                this.Invoke((MethodInvoker)delegate
                {
                    consoleOutput.AppendText($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
                    consoleOutput.SelectionStart = consoleOutput.TextLength;
                    consoleOutput.ScrollToCaret();
                });
            }
        }

        private void SetupTrayIcon()
        {
            trayIcon = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = "LEYSCO FISCALIZATION APP",
                Visible = true
            };

            var contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("Open Dashboard", null, (s, e) => OpenDashboard());
            contextMenu.Items.Add("-");
            contextMenu.Items.Add("Start Services", null, async (s, e) => await StartServicesAsync());
            contextMenu.Items.Add("Stop Services", null, async (s, e) => await StopServicesAsync());
            contextMenu.Items.Add("-");
            contextMenu.Items.Add("Exit", null, async (s, e) => await ExitApplicationAsync());

            trayIcon.ContextMenuStrip = contextMenu;
            trayIcon.DoubleClick += (s, e) => OpenDashboard();
        }

        private async Task StartServicesAsync()
        {
            if (isStarting) return;
            isStarting = true;

            try
            {
                LogToConsole("Starting API...");

                string apiPath = Path.Combine(installPath, "API", "SAPS4HANA.TIMS.API.exe");
                apiProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = apiPath,
                        WorkingDirectory = Path.GetDirectoryName(apiPath),
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    }
                };

                apiProcess.OutputDataReceived += (sender, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        LogToConsole($"API: {e.Data}");
                        if (e.Data.Contains("Application started"))
                        {
                            this.Invoke((MethodInvoker)async delegate
                            {
                                await Task.Delay(2000); // Wait for API to fully initialize

                                LogToConsole("Opening dashboard...");
                                OpenDashboard();

                                await Task.Delay(2000); // Wait before starting service

                                LogToConsole("Starting service...");
                                await StartServiceProcessAsync();
                            });
                        }
                    }
                };

                apiProcess.ErrorDataReceived += (sender, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        LogToConsole($"API Error: {e.Data}");
                    }
                };

                apiProcess.Start();
                apiProcess.BeginOutputReadLine();
                apiProcess.BeginErrorReadLine();

                this.Text = "LEYSCO FISCALIZATION APP (Running)";
                UpdateIcon(true);
            }
            catch (Exception ex)
            {
                LogToConsole($"Error starting services: {ex.Message}");
                MessageBox.Show($"Error starting services: {ex.Message}",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                await StopServicesAsync();
            }
            finally
            {
                isStarting = false;
            }
        }

        private async Task StartServiceProcessAsync()
        {
            try
            {
                string servicePath = Path.Combine(installPath, "Service", "SAPS4HANA.TIMS.Service.exe");
                serviceProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = servicePath,
                        WorkingDirectory = Path.GetDirectoryName(servicePath),
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    }
                };

                serviceProcess.OutputDataReceived += (sender, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        LogToConsole($"Service: {e.Data}");
                    }
                };

                serviceProcess.ErrorDataReceived += (sender, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        LogToConsole($"Service Error: {e.Data}");
                    }
                };

                serviceProcess.Start();
                serviceProcess.BeginOutputReadLine();
                serviceProcess.BeginErrorReadLine();

                LogToConsole("Service started successfully");
            }
            catch (Exception ex)
            {
                LogToConsole($"Error starting service: {ex.Message}");
                throw;
            }
        }

        private async Task StopServicesAsync()
        {
            try
            {
                LogToConsole("Stopping services...");
                this.Text = "LEYSCO FISCALIZATION APP (Stopping...)";

                if (serviceProcess?.HasExited == false)
                {
                    serviceProcess.Kill();
                    await Task.Delay(1000);
                    LogToConsole("Service stopped");
                }

                if (apiProcess?.HasExited == false)
                {
                    apiProcess.Kill();
                    await Task.Delay(1000);
                    LogToConsole("API stopped");
                }

                this.Text = "LEYSCO FISCALIZATION APP (Stopped)";
                UpdateIcon(false);
                trayIcon.ShowBalloonTip(3000, "Status", "Services stopped successfully", ToolTipIcon.Info);
                LogToConsole("All services stopped successfully");
            }
            catch (Exception ex)
            {
                LogToConsole($"Error stopping services: {ex.Message}");
                MessageBox.Show($"Error stopping services: {ex.Message}",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenDashboard()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "http://localhost:5000",
                    UseShellExecute = true
                };
                Process.Start(psi);
                LogToConsole("Dashboard opened successfully");
            }
            catch (Exception ex)
            {
                LogToConsole($"Error opening dashboard: {ex.Message}");
                MessageBox.Show($"Error opening dashboard: {ex.Message}",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task ExitApplicationAsync()
        {
            LogToConsole("Shutting down application...");
            await StopServicesAsync();
            healthCheckTimer.Stop();
            trayIcon.Visible = false;
            Application.Exit();
        }

        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            LogToConsole("Application starting...");
            await StartServicesAsync();
        }

        protected override async void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.WindowState = FormWindowState.Minimized;
                LogToConsole("Application minimized to tray");
            }
            else
            {
                LogToConsole("Application closing...");
                await StopServicesAsync();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized)
            {
                this.ShowInTaskbar = true;
            }
        }
    }
}