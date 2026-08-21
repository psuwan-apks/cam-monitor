using System;
using System.ComponentModel.DataAnnotations;

namespace CamMonitor.Core.Models
{
    public class ViewLayout
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = "Default Layout";

        public int Columns { get; set; } = 2;
        public int Rows { get; set; } = 2;

        /// <summary>
        /// JSON array mapping grid index slots to Camera IDs e.g. [{"slot": 0, "cameraId": 1}, {"slot": 1, "cameraId": 2}]
        /// </summary>
        public string SlotsJson { get; set; } = "[]";

        public bool IsDefault { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
