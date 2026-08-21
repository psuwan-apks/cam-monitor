using Microsoft.EntityFrameworkCore;
using CamMonitor.Core.Models;
using System;

namespace CamMonitor.Core.Data
{
    public class CamDbContext : DbContext
    {
        public DbSet<Camera> Cameras { get; set; } = null!;
        public DbSet<ViewLayout> ViewLayouts { get; set; } = null!;
        public DbSet<AiConfig> AiConfigs { get; set; } = null!;
        public DbSet<DetectionEvent> DetectionEvents { get; set; } = null!;
        public DbSet<SystemSettings> Settings { get; set; } = null!;

        public CamDbContext(DbContextOptions<CamDbContext> options) : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Seed default System Settings
            modelBuilder.Entity<SystemSettings>().HasData(new SystemSettings
            {
                Id = 1,
                StoragePath = "snapshots",
                SaveSnapshotsOnAlert = true,
                RetentionDays = 14,
                EnableSoundAlerts = true,
                Theme = "dark",
                DefaultGridColumns = 2
            });

            // Seed initial sample cameras (Synthetic streams work out-of-the-box!)
            modelBuilder.Entity<Camera>().HasData(
                new Camera
                {
                    Id = 1,
                    Name = "CAM-01 Main Entrance",
                    Url = "sim://motion",
                    StreamType = StreamType.Synthetic,
                    Fps = 15,
                    Width = 1280,
                    Height = 720,
                    Group = "Entrance",
                    Description = "Simulated entrance stream with motion detection",
                    IsEnabled = true,
                    CreatedAt = DateTime.UtcNow
                },
                new Camera
                {
                    Id = 2,
                    Name = "CAM-02 Parking Lot AI",
                    Url = "sim://ai-traffic",
                    StreamType = StreamType.Synthetic,
                    Fps = 20,
                    Width = 1280,
                    Height = 720,
                    Group = "Outdoors",
                    Description = "Simulated parking lot stream with vehicle & person tracking",
                    IsEnabled = true,
                    CreatedAt = DateTime.UtcNow
                },
                new Camera
                {
                    Id = 3,
                    Name = "CAM-03 Warehouse Tripwire",
                    Url = "sim://tripwire",
                    StreamType = StreamType.Synthetic,
                    Fps = 15,
                    Width = 1280,
                    Height = 720,
                    Group = "Warehouse",
                    Description = "Simulated tripwire entry zone feed",
                    IsEnabled = true,
                    CreatedAt = DateTime.UtcNow
                },
                new Camera
                {
                    Id = 4,
                    Name = "CAM-04 Color Test Grid",
                    Url = "sim://colorbars",
                    StreamType = StreamType.Synthetic,
                    Fps = 10,
                    Width = 1280,
                    Height = 720,
                    Group = "Diagnostics",
                    Description = "Color pattern generator feed",
                    IsEnabled = true,
                    CreatedAt = DateTime.UtcNow
                }
            );

            // Seed default layout
            modelBuilder.Entity<ViewLayout>().HasData(
                new ViewLayout
                {
                    Id = "default-2x2",
                    Name = "4-Camera Quad Grid (2x2)",
                    Columns = 2,
                    Rows = 2,
                    SlotsJson = "[{\"slot\":0,\"cameraId\":1},{\"slot\":1,\"cameraId\":2},{\"slot\":2,\"cameraId\":3},{\"slot\":3,\"cameraId\":4}]",
                    IsDefault = true,
                    CreatedAt = DateTime.UtcNow
                },
                new ViewLayout
                {
                    Id = "focus-1x1",
                    Name = "Single Stream Focus (1x1)",
                    Columns = 1,
                    Rows = 1,
                    SlotsJson = "[{\"slot\":0,\"cameraId\":1}]",
                    IsDefault = false,
                    CreatedAt = DateTime.UtcNow
                }
            );

            // Seed default AI configs
            modelBuilder.Entity<AiConfig>().HasData(
                new AiConfig { Id = 1, CameraId = 1, EnableMotionDetection = true, MotionSensitivity = 25.0, EnableObjectDetection = true, TargetObjects = "Person", EnableTripwire = false },
                new AiConfig { Id = 2, CameraId = 2, EnableMotionDetection = true, MotionSensitivity = 30.0, EnableObjectDetection = true, TargetObjects = "Person,Vehicle", EnableTripwire = false },
                new AiConfig { Id = 3, CameraId = 3, EnableMotionDetection = true, MotionSensitivity = 20.0, EnableObjectDetection = false, TargetObjects = "", EnableTripwire = true, TripwireStartX = 0.1, TripwireStartY = 0.5, TripwireEndX = 0.9, TripwireEndY = 0.5 },
                new AiConfig { Id = 4, CameraId = 4, EnableMotionDetection = false, MotionSensitivity = 50.0, EnableObjectDetection = false, TargetObjects = "", EnableTripwire = false }
            );
        }
    }
}
