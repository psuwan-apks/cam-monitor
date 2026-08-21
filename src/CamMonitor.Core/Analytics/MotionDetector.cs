using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using CamMonitor.Core.Models;

namespace CamMonitor.Core.Analytics
{
    public class MotionDetector
    {
        private readonly ConcurrentDictionary<int, byte[]> _lastFrameLumaBuffers = new ConcurrentDictionary<int, byte[]>();

        public (bool detected, double motionPercentage, List<BoundingBoxInfo> boundingBoxes) Process(int cameraId, Image<Rgba32> frame, double sensitivityThreshold)
        {
            int width = frame.Width;
            int height = frame.Height;
            int totalPixels = width * height;

            byte[] currentLuma = new byte[totalPixels];
            
            // Convert to Luminance buffer
            frame.ProcessPixelRows(accessor =>
            {
                for (int y = 0; y < accessor.Height; y++)
                {
                    Span<Rgba32> row = accessor.GetRowSpan(y);
                    int yOffset = y * width;
                    for (int x = 0; x < row.Length; x++)
                    {
                        ref Rgba32 pixel = ref row[x];
                        currentLuma[yOffset + x] = (byte)((pixel.R * 0.299) + (pixel.G * 0.587) + (pixel.B * 0.114));
                    }
                }
            });

            if (!_lastFrameLumaBuffers.TryGetValue(cameraId, out byte[]? prevLuma) || prevLuma.Length != totalPixels)
            {
                _lastFrameLumaBuffers[cameraId] = currentLuma;
                return (false, 0.0, new List<BoundingBoxInfo>());
            }

            // Compute Motion Pixel Difference
            int changedPixels = 0;
            int minDiff = (int)(50 - (sensitivityThreshold * 0.4)); // threshold mapping
            if (minDiff < 10) minDiff = 10;

            int minX = width, minY = height, maxX = 0, maxY = 0;

            for (int i = 0; i < totalPixels; i++)
            {
                int diff = Math.Abs(currentLuma[i] - prevLuma[i]);
                if (diff > minDiff)
                {
                    changedPixels++;
                    int x = i % width;
                    int y = i / width;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }

            _lastFrameLumaBuffers[cameraId] = currentLuma;

            double motionPercentage = (double)changedPixels / totalPixels * 100.0;
            bool motionDetected = motionPercentage >= (sensitivityThreshold * 0.05);

            var boxes = new List<BoundingBoxInfo>();
            if (motionDetected && maxX > minX && maxY > minY)
            {
                boxes.Add(new BoundingBoxInfo
                {
                    Label = $"Motion ({motionPercentage:F1}%)",
                    Confidence = Math.Min(1.0, motionPercentage / 10.0 + 0.5),
                    X = (float)minX / width,
                    Y = (float)minY / height,
                    Width = (float)(maxX - minX) / width,
                    Height = (float)(maxY - minY) / height,
                    ColorHex = "#00FF99"
                });
            }

            return (motionDetected, motionPercentage, boxes);
        }
    }
}
