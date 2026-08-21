using System;
using System.ComponentModel.DataAnnotations;

namespace CamMonitor.Core.Models
{
    public class DetectionEvent
    {
        [Key]
        public long Id { get; set; }

        public int CameraId { get; set; }
        public string CameraName { get; set; } = string.Empty;

        public string EventType { get; set; } = "MotionDetected"; // MotionDetected, ObjectDetected, TripwireCrossed
        public string Details { get; set; } = string.Empty;
        public double Confidence { get; set; } = 0.85;

        public string? BoundingBoxesJson { get; set; }
        public string? SnapshotPath { get; set; }

        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }

    public class SystemSettings
    {
        [Key]
        public int Id { get; set; } = 1;

        public string StoragePath { get; set; } = "recordings";
        public bool SaveSnapshotsOnAlert { get; set; } = true;
        public int RetentionDays { get; set; } = 7;
        public bool EnableSoundAlerts { get; set; } = true;
        public string Theme { get; set; } = "cyberpunk";
        public int DefaultGridColumns { get; set; } = 2;
    }
}
