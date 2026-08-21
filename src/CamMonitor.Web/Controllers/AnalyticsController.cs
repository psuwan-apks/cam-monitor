using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CamMonitor.Core.Data;
using CamMonitor.Core.Models;
using CamMonitor.Core.Services;

namespace CamMonitor.Web.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AnalyticsController : ControllerBase
    {
        private readonly CamDbContext _db;
        private readonly StreamManager _streamManager;
        private readonly SystemMonitorService _systemMonitor;

        public AnalyticsController(CamDbContext db, StreamManager streamManager, SystemMonitorService systemMonitor)
        {
            _db = db;
            _streamManager = streamManager;
            _systemMonitor = systemMonitor;
        }

        [HttpGet("configs")]
        public async Task<ActionResult<IEnumerable<AiConfig>>> GetAiConfigs()
        {
            return await _db.AiConfigs.AsNoTracking().ToListAsync();
        }

        [HttpGet("configs/{cameraId}")]
        public async Task<ActionResult<AiConfig>> GetAiConfig(int cameraId)
        {
            var config = await _db.AiConfigs.FirstOrDefaultAsync(a => a.CameraId == cameraId);
            if (config == null)
            {
                config = new AiConfig
                {
                    CameraId = cameraId,
                    EnableMotionDetection = true,
                    MotionSensitivity = 30.0,
                    EnableObjectDetection = true,
                    TargetObjects = "Person,Vehicle",
                    EnableTripwire = false
                };
                _db.AiConfigs.Add(config);
                await _db.SaveChangesAsync();
            }
            return config;
        }

        [HttpPut("configs/{cameraId}")]
        public async Task<IActionResult> UpdateAiConfig(int cameraId, [FromBody] AiConfig updated)
        {
            var config = await _db.AiConfigs.FirstOrDefaultAsync(a => a.CameraId == cameraId);
            if (config == null)
            {
                config = new AiConfig { CameraId = cameraId };
                _db.AiConfigs.Add(config);
            }

            config.EnableMotionDetection = updated.EnableMotionDetection;
            config.MotionSensitivity = updated.MotionSensitivity;
            config.EnableObjectDetection = updated.EnableObjectDetection;
            config.TargetObjects = updated.TargetObjects ?? "Person,Vehicle";
            config.EnableTripwire = updated.EnableTripwire;
            if (updated.TripwireStartX > 0 || updated.TripwireEndX > 0)
            {
                config.TripwireStartX = updated.TripwireStartX;
                config.TripwireStartY = updated.TripwireStartY;
                config.TripwireEndX = updated.TripwireEndX;
                config.TripwireEndY = updated.TripwireEndY;
            }
            config.LastUpdated = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            // Apply new AI config to live stream immediately
            var camera = await _db.Cameras.FindAsync(cameraId);
            if (camera != null && camera.IsEnabled)
            {
                _streamManager.StartCameraStream(camera, config);
            }

            return Ok(config);
        }

        [HttpGet("live/{cameraId}")]
        public IActionResult GetLiveAnalysis(int cameraId)
        {
            var analysis = _streamManager.GetLatestAnalysis(cameraId);
            if (analysis == null)
            {
                return Ok(new
                {
                    cameraId = cameraId,
                    motionDetected = false,
                    motionLevel = 0.0,
                    detectedObjectsCount = 0,
                    tripwireCrossed = false,
                    tripwireTotalCount = 0,
                    summaryText = "Standby"
                });
            }

            return Ok(new
            {
                cameraId = analysis.CameraId,
                motionDetected = analysis.MotionDetected,
                motionLevel = Math.Round(analysis.MotionLevel, 1),
                detectedObjectsCount = analysis.DetectedObjects.Count,
                tripwireCrossed = analysis.TripwireCrossed,
                tripwireTotalCount = analysis.TripwireTotalCount,
                summaryText = analysis.SummaryText
            });
        }

        [HttpGet("events")]
        public async Task<ActionResult<IEnumerable<DetectionEvent>>> GetEvents([FromQuery] int limit = 50)
        {
            return await _db.DetectionEvents
                .OrderByDescending(e => e.Timestamp)
                .Take(limit)
                .AsNoTracking()
                .ToListAsync();
        }

        [HttpGet("metrics")]
        public IActionResult GetMetrics()
        {
            int activeStreams = _db.Cameras.Count(c => c.IsEnabled);
            var metrics = _systemMonitor.GetCurrentMetrics(activeStreams);
            return Ok(metrics);
        }
    }
}
