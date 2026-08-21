using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Jpeg;
using CamMonitor.Core.Models;
using CamMonitor.Core.Analytics;
using IOPath = System.IO.Path;

namespace CamMonitor.Core.Services
{
    public class StreamFrameEventArgs : EventArgs
    {
        public int CameraId { get; set; }
        public byte[] FrameBytes { get; set; } = Array.Empty<byte>();
        public AnalysisResult? Analysis { get; set; }
    }

    public class StreamManager
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<StreamManager> _logger;
        private readonly IVideoAnalyzer _videoAnalyzer;
        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };

        private readonly ConcurrentDictionary<int, byte[]> _latestFrames = new();
        private readonly ConcurrentDictionary<int, AnalysisResult> _latestAnalysis = new();
        private readonly ConcurrentDictionary<int, CancellationTokenSource> _streamCancelTokens = new();
        private readonly ConcurrentDictionary<int, DateTime> _lastAlertTimes = new();

        // Track which camera IDs are HLS/browser-native so StreamsController returns placeholder
        private readonly ConcurrentDictionary<int, bool> _browserNativeStreams = new();

        public event EventHandler<StreamFrameEventArgs>? OnFrameAvailable;
        public event EventHandler<DetectionEvent>? OnDetectionAlert;

        public StreamManager(IServiceScopeFactory scopeFactory, ILogger<StreamManager> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _videoAnalyzer = new CompositeVideoAnalyzer();
        }

        public bool IsBrowserNativeStream(int cameraId)
            => _browserNativeStreams.TryGetValue(cameraId, out var v) && v;

        public void StartCameraStream(Camera camera, AiConfig? aiConfig = null)
        {
            StopCameraStream(camera.Id);

            // HLS streams are played natively in the browser via hls.js — no server-side decode loop needed
            if (camera.StreamType == StreamType.HLS)
            {
                _browserNativeStreams[camera.Id] = true;
                _logger.LogInformation("Camera {Id} ({Name}) uses HLS — browser-native playback (hls.js)", camera.Id, camera.Name);
                return;
            }
            _browserNativeStreams[camera.Id] = false;

            // RTSP cameras: check if FFmpeg binary is available, otherwise use synthetic fallback
            bool isRtsp = camera.StreamType == StreamType.RTSP
                       || camera.Url.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase)
                       || camera.Url.StartsWith("rtsps://", StringComparison.OrdinalIgnoreCase);

            bool ffmpegAvailable = IsFFmpegAvailable();

            if (isRtsp && ffmpegAvailable)
            {
                StartRtspFfmpegLoop(camera, aiConfig);
                return;
            }

            if (isRtsp && !ffmpegAvailable)
            {
                _logger.LogWarning("FFmpeg not found — RTSP camera {Id} ({Url}) falling back to synthetic stream. Install FFmpeg and add it to PATH.", camera.Id, camera.Url);
            }

            // Synthetic / MJPEG / fallback path
            StartSyntheticLoop(camera, aiConfig);
        }

        // -----------------------------------------------------------------------
        // RTSP via FFmpeg pipe (raw JPEG frames)
        // -----------------------------------------------------------------------
        private void StartRtspFfmpegLoop(Camera camera, AiConfig? aiConfig)
        {
            var cts = new CancellationTokenSource();
            _streamCancelTokens[camera.Id] = cts;

            Task.Run(async () =>
            {
                _logger.LogInformation("Starting RTSP FFmpeg loop for Camera {Id} ({Name}) URL: {Url}", camera.Id, camera.Name, camera.Url);

                while (!cts.Token.IsCancellationRequested)
                {
                    Process? ffmpeg = null;
                    try
                    {
                        // Build FFmpeg args: decode RTSP → mjpeg frames on stdout
                        string ffmpegArgs = BuildFfmpegArgs(camera);
                        string ffmpegExe = GetFfmpegExe();

                        var psi = new ProcessStartInfo(ffmpegExe, ffmpegArgs)
                        {
                            RedirectStandardOutput = true,
                            RedirectStandardError = false,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };

                        ffmpeg = Process.Start(psi)
                            ?? throw new InvalidOperationException("Failed to start FFmpeg process");

                        await ReadMjpegFramesFromStream(ffmpeg.StandardOutput.BaseStream, camera, aiConfig, cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "RTSP FFmpeg error for camera {Id} — reconnecting in 3s", camera.Id);
                        // Emit a "reconnecting" placeholder frame
                        _latestFrames[camera.Id] = GenerateStatusFrame(camera, "RTSP Reconnecting...", frameIndex: 0);
                        await Task.Delay(3000, cts.Token);
                    }
                    finally
                    {
                        try { ffmpeg?.Kill(); ffmpeg?.Dispose(); } catch { }
                    }
                }
            }, cts.Token);
        }

        private static string BuildFfmpegArgs(Camera camera)
        {
            // RTSP options: low latency, pull at camera FPS, output as raw MJPEG to stdout
            var sb = new System.Text.StringBuilder();
            sb.Append("-fflags nobuffer -flags low_delay ");
            sb.Append("-rtsp_transport tcp ");

            if (!string.IsNullOrEmpty(camera.Username) && !string.IsNullOrEmpty(camera.Password))
            {
                // Embed credentials into RTSP URL
                var uri = new Uri(camera.Url);
                string authedUrl = $"{uri.Scheme}://{Uri.EscapeDataString(camera.Username)}:{Uri.EscapeDataString(camera.Password)}@{uri.Host}:{uri.Port}{uri.PathAndQuery}";
                sb.Append($"-i \"{authedUrl}\" ");
            }
            else
            {
                sb.Append($"-i \"{camera.Url}\" ");
            }

            int fps = Math.Clamp(camera.Fps, 1, 30);
            sb.Append($"-vf \"fps={fps},scale={camera.Width}:{camera.Height}\" ");
            sb.Append("-f image2pipe -vcodec mjpeg -q:v 5 pipe:1");

            return sb.ToString();
        }

        private async Task ReadMjpegFramesFromStream(Stream source, Camera camera, AiConfig? aiConfig, CancellationToken ct)
        {
            // MJPEG frame delimiters: SOI = FF D8, EOI = FF D9
            var buffer = new byte[512 * 1024]; // 512 KB frame buffer
            var frameAccumulator = new System.Collections.Generic.List<byte>(128 * 1024);
            bool inFrame = false;

            while (!ct.IsCancellationRequested)
            {
                int bytesRead = await source.ReadAsync(buffer, 0, buffer.Length, ct);
                if (bytesRead == 0) break;

                for (int i = 0; i < bytesRead - 1; i++)
                {
                    if (!inFrame && buffer[i] == 0xFF && buffer[i + 1] == 0xD8)
                    {
                        inFrame = true;
                        frameAccumulator.Clear();
                    }

                    if (inFrame) frameAccumulator.Add(buffer[i]);

                    if (inFrame && i > 0 && buffer[i - 1] == 0xFF && buffer[i] == 0xD9)
                    {
                        frameAccumulator.Add(buffer[i]);
                        byte[] jpegBytes = frameAccumulator.ToArray();

                        await ProcessRawFrameBytes(jpegBytes, camera, aiConfig, ct);
                        inFrame = false;
                        frameAccumulator.Clear();
                    }
                }
            }
        }

        private async Task ProcessRawFrameBytes(byte[] jpegBytes, Camera camera, AiConfig? aiConfig, CancellationToken ct)
        {
            try
            {
                if (aiConfig != null && (aiConfig.EnableMotionDetection || aiConfig.EnableObjectDetection || aiConfig.EnableTripwire))
                {
                    using var ms = new MemoryStream(jpegBytes);
                    using var frameImage = Image.Load<Rgba32>(ms);
                    var analysis = _videoAnalyzer.AnalyzeFrame(camera.Id, frameImage, aiConfig);
                    _latestAnalysis[camera.Id] = analysis;
                    byte[] outBytes = analysis.AnnotatedFrameJpeg ?? jpegBytes;
                    _latestFrames[camera.Id] = outBytes;

                    if ((analysis.MotionDetected || analysis.TripwireCrossed) && ShouldAlert(camera.Id))
                        RaiseAlert(camera, analysis, outBytes);
                }
                else
                {
                    _latestFrames[camera.Id] = jpegBytes;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Frame decode error for camera {Id}", camera.Id);
            }

            await Task.CompletedTask;
        }

        // -----------------------------------------------------------------------
        // Synthetic / MJPEG snapshot loop
        // -----------------------------------------------------------------------
        private void StartSyntheticLoop(Camera camera, AiConfig? aiConfig)
        {
            var cts = new CancellationTokenSource();
            _streamCancelTokens[camera.Id] = cts;

            Task.Run(async () =>
            {
                long frameIndex = 0;
                int fps = Math.Clamp(camera.Fps, 1, 30);
                int frameDelayMs = 1000 / fps;

                _logger.LogInformation("Started synthetic/MJPEG loop for Camera {Id} ({Name}) at {Fps} FPS - URL: {Url}", camera.Id, camera.Name, fps, camera.Url);

                while (!cts.Token.IsCancellationRequested)
                {
                    try
                    {
                        frameIndex++;
                        byte[] frameBytes;
                        AnalysisResult? analysis = null;

                        bool isMjpegUrl = camera.Url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                                       || camera.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

                        if (isMjpegUrl)
                        {
                            // Try to fetch a single JPEG snapshot from the MJPEG endpoint
                            try
                            {
                                var response = await _httpClient.GetByteArrayAsync(camera.Url, cts.Token);
                                using var imgMs = new MemoryStream(response);
                                using var frameImage = Image.Load<Rgba32>(imgMs);

                                if (aiConfig != null && (aiConfig.EnableMotionDetection || aiConfig.EnableObjectDetection || aiConfig.EnableTripwire))
                                {
                                    analysis = _videoAnalyzer.AnalyzeFrame(camera.Id, frameImage, aiConfig);
                                    _latestAnalysis[camera.Id] = analysis;
                                    frameBytes = analysis.AnnotatedFrameJpeg ?? response;
                                    if ((analysis.MotionDetected || analysis.TripwireCrossed) && ShouldAlert(camera.Id))
                                        RaiseAlert(camera, analysis, frameBytes);
                                }
                                else
                                {
                                    frameBytes = response;
                                }
                            }
                            catch
                            {
                                // Fallback to synthetic frame on connection error
                                using var fallbackImg = GenerateCameraFrameImage(camera, frameIndex);
                                frameBytes = ToJpegBytes(fallbackImg);
                            }
                        }
                        else
                        {
                            // Synthetic generator (sim:// mode)
                            using var frameImage = GenerateCameraFrameImage(camera, frameIndex);

                            if (aiConfig != null && (aiConfig.EnableMotionDetection || aiConfig.EnableObjectDetection || aiConfig.EnableTripwire))
                            {
                                analysis = _videoAnalyzer.AnalyzeFrame(camera.Id, frameImage, aiConfig);
                                _latestAnalysis[camera.Id] = analysis;
                                frameBytes = analysis.AnnotatedFrameJpeg ?? ToJpegBytes(frameImage);
                                if ((analysis.MotionDetected || analysis.TripwireCrossed) && ShouldAlert(camera.Id))
                                    RaiseAlert(camera, analysis, frameBytes);
                            }
                            else
                            {
                                frameBytes = ToJpegBytes(frameImage);
                            }
                        }

                        _latestFrames[camera.Id] = frameBytes;
                        OnFrameAvailable?.Invoke(this, new StreamFrameEventArgs { CameraId = camera.Id, FrameBytes = frameBytes, Analysis = analysis });

                        await Task.Delay(frameDelayMs, cts.Token);
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error in stream loop for camera {Id}", camera.Id);
                        await Task.Delay(1000, cts.Token);
                    }
                }
            }, cts.Token);
        }

        // -----------------------------------------------------------------------
        // Stop / Query
        // -----------------------------------------------------------------------
        public void StopCameraStream(int cameraId)
        {
            if (_streamCancelTokens.TryRemove(cameraId, out var cts))
            {
                cts.Cancel();
                cts.Dispose();
                _logger.LogInformation("Stopped stream loop for Camera ID {Id}", cameraId);
            }
            _browserNativeStreams.TryRemove(cameraId, out _);
        }

        public byte[]? GetLatestFrame(int cameraId) =>
            _latestFrames.TryGetValue(cameraId, out var f) ? f : null;

        public AnalysisResult? GetLatestAnalysis(int cameraId) =>
            _latestAnalysis.TryGetValue(cameraId, out var r) ? r : null;

        // -----------------------------------------------------------------------
        // Frame generation helpers
        // -----------------------------------------------------------------------
        private Image<Rgba32> GenerateCameraFrameImage(Camera camera, long frameIndex)
        {
            string url = camera.Url.ToLowerInvariant();
            string mode = url switch
            {
                _ when url.Contains("color") || url.Contains("diag") => "colorbars",
                _ when url.Contains("traffic") || url.Contains("park") || url.Contains("ai") => "ai-traffic",
                _ when url.Contains("trip") || url.Contains("door") || url.Contains("gate") => "tripwire",
                _ => "motion"
            };

            var img = SyntheticStreamGenerator.GenerateFrame(mode, camera.Width, camera.Height, frameIndex);
            img.Mutate(ctx =>
            {
                ctx.Fill(Color.FromRgba(10, 14, 23, 200), new RectangleF(0, 0, camera.Width, 34));
                ctx.Fill(Color.FromRgb(0, 255, 153), new RectangleF(12, 11, 10, 10));
            });
            return img;
        }

        private byte[] GenerateStatusFrame(Camera camera, string message, long frameIndex)
        {
            using var img = new Image<Rgba32>(camera.Width, camera.Height);
            img.Mutate(ctx =>
            {
                ctx.Fill(Color.FromRgb(10, 14, 23));
                ctx.Fill(Color.FromRgba(0, 242, 254, 40), new RectangleF(0, 0, camera.Width, 40));
            });
            return ToJpegBytes(img);
        }

        private static byte[] ToJpegBytes(Image<Rgba32> image)
        {
            using var ms = new MemoryStream();
            image.Save(ms, new JpegEncoder { Quality = 78 });
            return ms.ToArray();
        }

        // -----------------------------------------------------------------------
        // Alert helpers
        // -----------------------------------------------------------------------
        private bool ShouldAlert(int cameraId)
        {
            DateTime last = _lastAlertTimes.GetOrAdd(cameraId, DateTime.MinValue);
            if ((DateTime.UtcNow - last).TotalSeconds < 4.0) return false;
            _lastAlertTimes[cameraId] = DateTime.UtcNow;
            return true;
        }

        private void RaiseAlert(Camera camera, AnalysisResult analysis, byte[] snapshotBytes)
        {
            try
            {
                string snapshotDir = IOPath.Combine(Directory.GetCurrentDirectory(), "wwwroot", "snapshots");
                Directory.CreateDirectory(snapshotDir);

                string filename = $"alert_cam_{camera.Id}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.jpg";
                File.WriteAllBytes(IOPath.Combine(snapshotDir, filename), snapshotBytes);

                string eventType = analysis.TripwireCrossed ? "TripwireCrossed"
                    : analysis.MotionDetected ? "MotionDetected" : "ObjectDetected";

                var alert = new DetectionEvent
                {
                    CameraId = camera.Id,
                    CameraName = camera.Name,
                    EventType = eventType,
                    Details = string.IsNullOrEmpty(analysis.SummaryText) ? $"Alert on {camera.Name}" : analysis.SummaryText,
                    Confidence = 0.92,
                    SnapshotPath = $"/snapshots/{filename}",
                    Timestamp = DateTime.UtcNow
                };
                OnDetectionAlert?.Invoke(this, alert);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error raising alert for camera {Id}", camera.Id);
            }
        }

        // -----------------------------------------------------------------------
        // FFmpeg binary detection (local project folder first, then system PATH)
        // -----------------------------------------------------------------------
        private static string? _ffmpegExePath = null;
        private static bool? _ffmpegAvailable = null;

        private static string GetFfmpegExe()
        {
            if (_ffmpegExePath != null) return _ffmpegExePath;

            // 1. Check beside the running executable
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates = new[]
            {
                System.IO.Path.Combine(exeDir, "ffmpeg", "ffmpeg.exe"),
                System.IO.Path.Combine(exeDir, "ffmpeg.exe"),
                // 2. Walk up to project root (dev-time: src/CamMonitor.Web/bin/Debug/net8.0 → root)
                System.IO.Path.GetFullPath(System.IO.Path.Combine(exeDir, @"..\..\..\..\..\..", "ffmpeg", "ffmpeg.exe")),
                System.IO.Path.GetFullPath(System.IO.Path.Combine(exeDir, @"..\..\..\..\..", "ffmpeg", "ffmpeg.exe")),
                System.IO.Path.GetFullPath(System.IO.Path.Combine(exeDir, @"..\..\..\..", "ffmpeg", "ffmpeg.exe")),
                System.IO.Path.GetFullPath(System.IO.Path.Combine(exeDir, @"..\..\..", "ffmpeg", "ffmpeg.exe")),
                // 3. Current working directory
                System.IO.Path.Combine(Directory.GetCurrentDirectory(), "ffmpeg", "ffmpeg.exe"),
            };

            foreach (var path in candidates)
            {
                if (File.Exists(path))
                {
                    _ffmpegExePath = path;
                    return path;
                }
            }

            // 4. Fall back to system PATH
            _ffmpegExePath = "ffmpeg";
            return _ffmpegExePath;
        }

        private static bool IsFFmpegAvailable()
        {
            if (_ffmpegAvailable.HasValue) return _ffmpegAvailable.Value;
            try
            {
                string exe = GetFfmpegExe();
                var p = Process.Start(new ProcessStartInfo(exe, "-version")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                p?.WaitForExit(3000);
                _ffmpegAvailable = (p?.ExitCode == 0);
            }
            catch
            {
                _ffmpegAvailable = false;
            }
            return _ffmpegAvailable.Value;
        }
    }
}
