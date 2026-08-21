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
    public class CamerasController : ControllerBase
    {
        private readonly CamDbContext _db;
        private readonly StreamManager _streamManager;

        public CamerasController(CamDbContext db, StreamManager streamManager)
        {
            _db = db;
            _streamManager = streamManager;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Camera>>> GetCameras()
        {
            return await _db.Cameras.AsNoTracking().ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Camera>> GetCamera(int id)
        {
            var camera = await _db.Cameras.FindAsync(id);
            if (camera == null) return NotFound();
            return camera;
        }

        [HttpPost]
        public async Task<ActionResult<Camera>> CreateCamera(Camera camera)
        {
            camera.CreatedAt = DateTime.UtcNow;
            camera.UpdatedAt = DateTime.UtcNow;

            _db.Cameras.Add(camera);
            await _db.SaveChangesAsync();

            // Create default AI Config
            var aiConfig = new AiConfig { CameraId = camera.Id, EnableMotionDetection = true };
            _db.AiConfigs.Add(aiConfig);
            await _db.SaveChangesAsync();

            if (camera.IsEnabled)
            {
                _streamManager.StartCameraStream(camera, aiConfig);
            }

            return CreatedAtAction(nameof(GetCamera), new { id = camera.Id }, camera);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateCamera(int id, Camera camera)
        {
            if (id != camera.Id) return BadRequest();

            camera.UpdatedAt = DateTime.UtcNow;
            _db.Entry(camera).State = EntityState.Modified;

            try
            {
                await _db.SaveChangesAsync();

                var aiConfig = await _db.AiConfigs.FirstOrDefaultAsync(a => a.CameraId == camera.Id);
                if (camera.IsEnabled)
                {
                    _streamManager.StartCameraStream(camera, aiConfig);
                }
                else
                {
                    _streamManager.StopCameraStream(camera.Id);
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!_db.Cameras.Any(e => e.Id == id)) return NotFound();
                throw;
            }

            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCamera(int id)
        {
            var camera = await _db.Cameras.FindAsync(id);
            if (camera == null) return NotFound();

            _streamManager.StopCameraStream(id);
            _db.Cameras.Remove(camera);

            var aiConfigs = _db.AiConfigs.Where(a => a.CameraId == id);
            _db.AiConfigs.RemoveRange(aiConfigs);

            await _db.SaveChangesAsync();
            return NoContent();
        }
    }
}
