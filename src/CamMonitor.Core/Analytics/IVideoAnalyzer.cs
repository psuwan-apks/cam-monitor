using System;
using System.Collections.Generic;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using CamMonitor.Core.Models;

namespace CamMonitor.Core.Analytics
{
    public class BoundingBoxInfo
    {
        public string Label { get; set; } = "Object";
        public double Confidence { get; set; } = 0.90;
        public float X { get; set; } // 0.0 - 1.0 relative
        public float Y { get; set; } // 0.0 - 1.0 relative
        public float Width { get; set; } // 0.0 - 1.0 relative
        public float Height { get; set; } // 0.0 - 1.0 relative
        public string ColorHex { get; set; } = "#00FF66";
    }

    public class AnalysisResult
    {
        public int CameraId { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public bool MotionDetected { get; set; }
        public double MotionLevel { get; set; } // Percentage 0-100
        public List<BoundingBoxInfo> DetectedObjects { get; set; } = new List<BoundingBoxInfo>();
        public bool TripwireCrossed { get; set; }
        public int TripwireTotalCount { get; set; }
        public string SummaryText { get; set; } = string.Empty;
        public byte[]? AnnotatedFrameJpeg { get; set; }
    }

    public interface IVideoAnalyzer
    {
        AnalysisResult AnalyzeFrame(int cameraId, Image<Rgba32> currentFrame, AiConfig config);
    }
}
