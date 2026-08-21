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
                    await WaitForServerAsync();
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
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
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
                var psi = new ProcessStartInfo("dotnet", "run")
                {
                    WorkingDirectory = webProjectDir,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                _webServerProcess = Process.Start(psi);
            }
        }

        private async Task WaitForServerAsync()
        {
            for (int i = 0; i < 30; i++)
            {
                if (await CheckServerRunningAsync()) return;
                await Task.Delay(500);
            }
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            try
            {
                if (_webServerProcess != null && !_webServerProcess.HasExited)
                {
                    _webServerProcess.Kill();
                    _webServerProcess.Dispose();
                }
            }
            catch { }
        }
    }
}