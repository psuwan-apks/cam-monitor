# VisionGuard AI - Multi-Camera IP Monitoring & AI Video Analytics (.NET 8)

**VisionGuard AI** is an enterprise-grade, high-performance C# .NET 8 application designed for real-time IP camera monitoring, dynamic multi-video grid management via Web View, and extensible AI / image processing video analytics pipelines.

---

## 🌟 Key Features

1. **📺 Multi-Video Streaming via Web View**
   - Configurable grid layouts: **Single (1x1)**, **Quad (2x2)**, **9-Split (3x3)**, and **Focus (1+5)**.
   - Low-latency HTTP MJPEG, RTSP, HLS, and MP4 stream playback.
   - Built-in **Synthetic Test Feeds** (`sim://motion`, `sim://ai-traffic`, `sim://tripwire`, `sim://colorbars`) allowing immediate testing without physical camera hardware.
   - On-Screen Display (OSD): Live FPS metrics, stream status indicators, digital zoom, and instant snapshot capture.

2. **⚙️ Camera & Grid Layout Management**
   - Add, edit, test, and remove IP cameras.
   - Configure RTSP credentials, custom FPS limits, resolution, and grouping tags.
   - SQLite persistent database storage via Entity Framework Core (`cammonitor.db`).

3. **🧠 AI & Image Processing Video Analytics Engine**
   - **Selectable Analysis**: Single stream focus mode or multi-stream parallel AI analysis.
   - **Modular Analyzers**:
     - **Motion Detection**: High-speed frame-differencing algorithm with configurable sensitivity threshold and real-time bounding box highlights.
     - **AI Object Classifier**: Target filters for **Person**, **Vehicle**, and **Face** detection with confidence score annotations.
     - **Virtual Tripwire**: Entry/exit line crossing detection counter with visual vector trigger.
   - **Extensible AI Architecture**: Simple `IVideoAnalyzer` C# interface ready for custom YOLO, ONNX Runtime, OpenCV, or cloud vision model integrations.

4. **🚨 Real-Time Security Event Timeline & Snapshots**
   - Automated JPEG snapshot capture upon motion or line-crossing alert trigger.
   - Filterable timeline table of security events with image preview modal.
   - Real-time SignalR WebSocket alerts broadcast to connected clients.
   - System telemetry widget tracking CPU load, RAM usage, and active stream counts.

5. **💻 Dual Deployment Options**
   - **Web Application (`CamMonitor.Web`)**: Standalone ASP.NET Core server accessible via any modern web browser.
   - **Windows Desktop App (`CamMonitor.Desktop`)**: Native WPF application embedding Microsoft Edge WebView2.

---

## 🏗️ Architecture & Project Structure

```
cam-monitor/
├── CamMonitor.sln
├── README.md
├── src/
│   ├── CamMonitor.Core/             # Shared C# Class Library (.NET 8)
│   │   ├── Models/                  # Camera, ViewLayout, AiConfig, DetectionEvent, SystemSettings
│   │   ├── Data/                    # EF Core SQLite DbContext (CamDbContext)
│   │   ├── Analytics/               # IVideoAnalyzer, MotionDetector, AiObjectDetector, TripwireAnalyzer
│   │   └── Services/                # StreamManager, SyntheticStreamGenerator, SystemMonitorService
│   │
│   ├── CamMonitor.Web/              # ASP.NET Core 8 Web Server
│   │   ├── Controllers/             # REST APIs (Cameras, Layouts, Streams, Analytics)
│   │   ├── Hubs/                    # SignalR CameraHub for live alerts
│   │   ├── Program.cs               # Kestrel configuration & background stream startup
│   │   └── wwwroot/                 # Modern Cyberpunk Web View UI
│   │       ├── index.html           # Dashboard Single Page App
│   │       ├── css/app.css          # Glassmorphism dark styling & responsive grid
│   │       └── js/app.js            # SignalR, video player, and API controller
│   │
│   └── CamMonitor.Desktop/          # WPF Native Windows Desktop Application (.NET 8)
│       ├── MainWindow.xaml          # WebView2 container & splash overlay
│       └── MainWindow.xaml.cs       # Embedded server launcher and WebView2 bridge
```

---

## 🚀 Prerequisites

- **.NET 8 SDK** (or higher): [Download .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0)
- **Windows 10/11** (for the WPF Desktop launcher; Web project runs cross-platform on Windows/Linux/macOS)
- **Microsoft Edge WebView2 Runtime** (installed by default on Windows 10/11)

---

## 🛠️ How to Build and Run

### 1. Build the Entire Solution
Open a terminal in the root directory and execute:
```powershell
dotnet build CamMonitor.sln
```

---

### 2. Option A: Run as Standalone Web Application
Launch the ASP.NET Core web server:
```powershell
dotnet run --project src/CamMonitor.Web/CamMonitor.Web.csproj
```
Open your web browser and navigate to:
```
http://localhost:5000
```

---

### 3. Option B: Run as Native Windows Desktop Application
Launch the WPF WebView2 desktop application:
```powershell
dotnet run --project src/CamMonitor.Desktop/CamMonitor.Desktop.csproj
```
*The desktop app automatically bootstraps the background engine and renders the full UI inside a native desktop window.*

---

## 📖 User Guide

### Live Video Grid
1. Use the **Layout** selector in the top-right header to switch between `2x2`, `1x1`, `3x3`, or `1+5 Focus`.
2. Hover over any camera tile to access quick controls:
   - 🔍 **Zoom In / Reset Zoom**: Digital zoom on stream region.
   - 📷 **Take Snapshot**: Download or view the current full-resolution frame.
   - 🧠 **Focus AI Analysis**: Jump straight to the AI Video Analytics Studio with this camera selected.

### Adding Real IP Cameras (RTSP / MJPEG)
1. Navigate to **Camera Setup** in the sidebar.
2. Click **Register New IP Camera**.
3. Configure the camera parameters:
   - **Stream Type**: Select `RTSP`, `HTTP MJPEG`, `HLS`, or `Synthetic Test Generator`.
   - **Stream URL**: 
     - RTSP example: `rtsp://192.168.1.100:554/stream1`
     - MJPEG example: `http://192.168.1.100:8080/video`
     - Synthetic test example: `sim://motion` or `sim://ai-traffic`
   - **Credentials**: Enter username/password if authentication is required.
   - **FPS & Group**: Set stream frame rate and category tag (e.g., `Entrance`, `Perimeter`).
4. Click **Save Camera** to begin live streaming immediately.

### Configuring AI & Image Processing
1. Navigate to **AI Video Analytics** in the sidebar.
2. Select your target camera stream from the dropdown.
3. Toggle and configure the desired analysis modules:
   - **Motion Detection**: Adjust the sensitivity threshold slider (higher values detect subtle motion).
   - **AI Object Classifier**: Select target object classes (**Person**, **Vehicle**, **Face**).
   - **Virtual Tripwire**: Enable virtual tripwire entry/exit counting.
4. Click **Apply AI Configuration** to update the pipeline in real time.

### Viewing Alert Events & Snapshots
1. Navigate to **Alert Events** in the sidebar.
2. View timestamped logs of motion alerts, object classifications, and line-crossing detections.
3. Click the **View** button on any event to inspect the high-resolution snapshot captured during the alert.

---

## 🧩 Extending Video Analysis & AI Pipelines

The application uses an interface-driven architecture (`IVideoAnalyzer`). You can plug in custom AI models (ONNX Runtime, YOLOv8, OpenCV, or Azure AI Vision) by implementing `IVideoAnalyzer`:

```csharp
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using CamMonitor.Core.Models;
using CamMonitor.Core.Analytics;

public class CustomYoloAnalyzer : IVideoAnalyzer
{
    public AnalysisResult AnalyzeFrame(int cameraId, Image<Rgba32> currentFrame, AiConfig config)
    {
        var result = new AnalysisResult { CameraId = cameraId };

        // 1. Run your inference engine (e.g., ONNX Runtime / YOLO)
        // ...
        
        // 2. Populate bounding boxes
        result.DetectedObjects.Add(new BoundingBoxInfo
        {
            Label = "Person",
            Confidence = 0.95,
            X = 0.3f,
            Y = 0.2f,
            Width = 0.25f,
            Height = 0.6f,
            ColorHex = "#00FF99"
        });

        return result;
    }
}
```
Register your custom analyzer in [`StreamManager.cs`](file:///c:/Users/psuwa/OneDrive/Desktop/_dir4dev/app-dotnet/cam-monitor/src/CamMonitor.Core/Services/StreamManager.cs) to activate it across all incoming streams.

---

## 📄 License
This project is open-source and free to use for monitoring, development, and research purposes.
