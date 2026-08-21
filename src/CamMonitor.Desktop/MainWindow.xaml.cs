using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;

namespace CamMonitor.Desktop
{
    public partial class MainWindow : Window
    {
        private Process? _webServerProcess;
        private const string WebUrl = "http://localhost:5000";

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
            Closed += MainWindow_Closed;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                bool serverRunning = await CheckServerRunningAsync();
                if (!serverRunning)
                {
                    StartLocalWebServer();
                    bool ready = await WaitForServerAsync();
                    if (!ready)
                    {
                        MessageBox.Show("Timed out waiting for CamMonitor Web server to start on http://localhost:5000.", "VisionGuard AI Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }

                await webView.EnsureCoreWebView2Async();
                webView.Source = new Uri(WebUrl);

                loadingOverlay.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to initialize Web View: {ex.Message}", "VisionGuard AI Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task<bool> CheckServerRunningAsync()
        {
            try
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
                var response = await client.GetAsync(WebUrl);
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        private void StartLocalWebServer()
        {
            string webProjectDir = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "CamMonitor.Web"));
            if (Directory.Exists(webProjectDir))
            {
                var psi = new ProcessStartInfo("dotnet", "run --no-launch-profile --urls http://localhost:5000")
                {
                    WorkingDirectory = webProjectDir,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                _webServerProcess = Process.Start(psi);
            }
            else
            {
                string webDll = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "CamMonitor.Web.dll");
                if (File.Exists(webDll))
                {
                    var psi = new ProcessStartInfo("dotnet", $"\"{webDll}\" --urls http://localhost:5000")
                    {
                        WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    _webServerProcess = Process.Start(psi);
                }
            }
        }

        private async Task<bool> WaitForServerAsync()
        {
            for (int i = 0; i < 40; i++)
            {
                if (await CheckServerRunningAsync()) return true;
                await Task.Delay(500);
            }
            return false;
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            try
            {
                if (_webServerProcess != null && !_webServerProcess.HasExited)
                {
                    _webServerProcess.Kill(entireProcessTree: true);
                    _webServerProcess.Dispose();
                }
            }
            catch { }
        }
    }
}