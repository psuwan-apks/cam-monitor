using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using CamMonitor.Core.Services;
using CamMonitor.Core.Data;
using CamMonitor.Core.Models;

namespace CamMonitor.Web.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class StreamsController : ControllerBase
    {
        private readonly StreamManager _streamManager;
        private readonly CamDbContext _db;

        public StreamsController(StreamManager streamManager, CamDbContext db)
        {
            _streamManager = streamManager;
            _db = db;
        }

        /// <summary>
        /// MJPEG multipart stream endpoint — used for synthetic, RTSP-transcoded, and MJPEG cameras.
        /// HLS cameras return a 204 here; the browser uses hls.js directly.
        /// </summary>
        [HttpGet("{id}/mjpeg")]
        public async Task GetMjpegStream(int id, CancellationToken cancellationToken)
        {
            // HLS cameras are played browser-side via hls.js — serve no MJPEG
            if (_streamManager.IsBrowserNativeStream(id))
            {
                Response.StatusCode = 204;
                return;
            }

            Response.Headers["Content-Type"] = "multipart/x-mixed-replace; boundary=--frame";
            Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["Expires"] = "0";
            Response.Headers["X-Accel-Buffering"] = "no";

            Stream outputStream = Response.Body;
            byte[] boundary = System.Text.Encoding.ASCII.GetBytes("\r\n--frame\r\nContent-Type: image/jpeg\r\n\r\n");

            while (!cancellationToken.IsCancellationRequested)
            {
                byte[]? frameBytes = _streamManager.GetLatestFrame(id);
                if (frameBytes != null && frameBytes.Length > 0)
                {
                    try
                    {
                        await outputStream.WriteAsync(boundary, cancellationToken);
                        await outputStream.WriteAsync(frameBytes, cancellationToken);
                        await outputStream.FlushAsync(cancellationToken);
                    }
                    catch
                    {
                        break;
                    }
                }
                await Task.Delay(33, cancellationToken); // ~30 FPS delivery tick
            }
        }

        /// <summary>
        /// Returns stream metadata including type and URL — used by the frontend to decide
        /// whether to render an MJPEG img tag or a hls.js video element.
        /// </summary>
        [HttpGet("{id}/info")]
        public IActionResult GetStreamInfo(int id)
        {
            var camera = _db.Cameras.FirstOrDefault(c => c.Id == id);
            if (camera == null) return NotFound();

            bool isHls = camera.StreamType == StreamType.HLS
                      || camera.Url.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase);

            bool isRtsp = camera.StreamType == StreamType.RTSP
                       || camera.Url.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase);

            return Ok(new
            {
                id = camera.Id,
                name = camera.Name,
                streamType = (int)camera.StreamType,
                isHls = isHls,
                isRtsp = isRtsp,
                isBrowserNative = isHls,
                hlsUrl = isHls ? camera.Url : null,
                mjpegUrl = isHls ? null : $"/api/streams/{id}/mjpeg"
            });
        }

        /// <summary>
        /// Returns a single JPEG snapshot of the latest frame.
        /// </summary>
        [HttpGet("{id}/snapshot")]
        public IActionResult GetSnapshot(int id)
        {
            byte[]? frameBytes = _streamManager.GetLatestFrame(id);
            if (frameBytes == null || frameBytes.Length == 0)
                return NotFound(new { error = "No frame available yet — stream may still be buffering." });

            return File(frameBytes, "image/jpeg");
        }
    }
}
