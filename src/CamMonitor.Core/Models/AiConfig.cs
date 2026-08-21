using System;
using System.ComponentModel.DataAnnotations;

namespace CamMonitor.Core.Models
{
    public class AiConfig
    {
        [Key]
        public int Id { get; set; }

        public int CameraId { get; set; }

        public bool EnableMotionDetection { get; set; } = true;
        public double MotionSensitivity { get; set; } = 30.0; // 1-100 threshold

        public bool EnableObjectDetection { get; set; } = true;
        public string TargetObjects { get; set; } = "Person,Vehicle,Face"; // CSV

        public bool EnableTripwire { get; set; } = false;
        public double TripwireStartX { get; set; } = 0.2;
        public double TripwireStartY { get; set; } = 0.5;
        public double TripwireEndX { get; set; } = 0.8;
        public double TripwireEndY { get; set; } = 0.5;

        public int TotalTripwireCrossings { get; set; } = 0;
        public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
    }
}
