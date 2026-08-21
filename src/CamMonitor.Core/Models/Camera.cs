using System;
using System.ComponentModel.DataAnnotations;

namespace CamMonitor.Core.Models
{
    public enum StreamType
    {
        Synthetic = 0,
        MJPEG = 1,
        RTSP = 2,
        HLS = 3,
        VideoLoop = 4
    }

    public class Camera
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        public string Url { get; set; } = string.Empty;

        public StreamType StreamType { get; set; } = StreamType.Synthetic;

        public string? Username { get; set; }
        public string? Password { get; set; }

        public int Fps { get; set; } = 15;
        public int Width { get; set; } = 1280;
        public int Height { get; set; } = 720;

        public bool IsEnabled { get; set; } = true;
        public bool PtzSupported { get; set; } = true;

        public string Group { get; set; } = "General";
        public string Description { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
