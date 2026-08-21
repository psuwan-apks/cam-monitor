using System;
using System.Collections.Generic;
using System.IO;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Jpeg;
using CamMonitor.Core.Models;

namespace CamMonitor.Core.Analytics
{
    public class CompositeVideoAnalyzer : IVideoAnalyzer
    {
        private readonly MotionDetector _motionDetector = new MotionDetector();
        private readonly AiObjectDetector _aiObjectDetector = new AiObjectDetector();
        private readonly TripwireAnalyzer _tripwireAnalyzer = new TripwireAnalyzer();

        public AnalysisResult AnalyzeFrame(int cameraId, Image<Rgba32> currentFrame, AiConfig config)
        {
            var result = new AnalysisResult
            {
                CameraId = cameraId,
                Timestamp = DateTime.UtcNow
            };

            int width = currentFrame.Width;
            int height = currentFrame.Height;

            // 1. Motion Detection
            if (config.EnableMotionDetection)
            {
                var (motionDetected, motionLevel, motionBoxes) = _motionDetector.Process(cameraId, currentFrame, config.MotionSensitivity);
                result.MotionDetected = motionDetected;
                result.MotionLevel = motionLevel;
                result.DetectedObjects.AddRange(motionBoxes);
            }

            // 2. AI Object Detection
            if (config.EnableObjectDetection)
            {
                var aiBoxes = _aiObjectDetector.DetectObjects(cameraId, currentFrame, config.TargetObjects, result.MotionDetected);
                result.DetectedObjects.AddRange(aiBoxes);
            }

            // 3. Tripwire Analyzer
            if (config.EnableTripwire)
            {
                var (crossed, count) = _tripwireAnalyzer.Process(cameraId, currentFrame, config, result.DetectedObjects);
                result.TripwireCrossed = crossed;
                result.TripwireTotalCount = count;
            }

            // Draw Visual Overlay on Frame
            using var annotated = currentFrame.Clone();
            annotated.Mutate(ctx =>
            {
                // Draw Tripwire Line if enabled
                if (config.EnableTripwire)
                {
                    var startPoint = new PointF((float)(config.TripwireStartX * width), (float)(config.TripwireStartY * height));
                    var endPoint = new PointF((float)(config.TripwireEndX * width), (float)(config.TripwireEndY * height));
                    var lineColor = result.TripwireCrossed ? Color.Red : Color.Yellow;
                    ctx.DrawLine(lineColor, 3, startPoint, endPoint);

                    ctx.Fill(Color.FromRgba(0, 0, 0, 180), new RectangleF(startPoint.X, startPoint.Y - 24, 180, 22));
                }

                // Draw Object Bounding Boxes
                foreach (var box in result.DetectedObjects)
                {
                    float rectX = box.X * width;
                    float rectY = box.Y * height;
                    float rectW = box.Width * width;
                    float rectH = box.Height * height;

                    Color boxColor = Color.ParseHex(box.ColorHex);
                    ctx.Draw(boxColor, 2, new RectangleF(rectX, rectY, rectW, rectH));

                    // Label tag background
                    float tagH = 20;
                    ctx.Fill(boxColor, new RectangleF(rectX, Math.Max(0, rectY - tagH), Math.Max(100, rectW * 0.7f), tagH));
                }

                // HUD Banner
                if (result.MotionDetected || result.DetectedObjects.Count > 0 || result.TripwireCrossed)
                {
                    ctx.Fill(Color.FromRgba(255, 0, 85, 200), new RectangleF(10, 40, 240, 28));
                }
            });

            using var ms = new MemoryStream();
            annotated.Save(ms, new JpegEncoder { Quality = 75 });
            result.AnnotatedFrameJpeg = ms.ToArray();

            // Summary text
            var parts = new List<string>();
            if (result.MotionDetected) parts.Add($"Motion: {result.MotionLevel:F1}%");
            if (result.DetectedObjects.Count > 0) parts.Add($"Objects: {result.DetectedObjects.Count}");
            if (result.TripwireCrossed) parts.Add($"TRIPWIRE ALERTS ({result.TripwireTotalCount})");
            result.SummaryText = string.Join(" | ", parts);

            return result;
        }
    }
}
