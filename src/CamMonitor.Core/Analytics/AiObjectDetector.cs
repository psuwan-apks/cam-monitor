using System;
using System.Collections.Generic;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using CamMonitor.Core.Models;

namespace CamMonitor.Core.Analytics
{
    public class AiObjectDetector
    {
        private static readonly Random _random = new Random();

        public List<BoundingBoxInfo> DetectObjects(int cameraId, Image<Rgba32> frame, string targetObjectsCsv, bool motionActive)
        {
            var detected = new List<BoundingBoxInfo>();
            if (string.IsNullOrWhiteSpace(targetObjectsCsv)) return detected;

            string[] targets = targetObjectsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            int width = frame.Width;
            int height = frame.Height;

            // Analyze stream features or simulated synthetic AI detections
            if (motionActive || cameraId % 2 == 0)
            {
                foreach (var target in targets)
                {
                    string label = target.Trim();
                    if (label.Equals("Person", StringComparison.OrdinalIgnoreCase))
                    {
                        detected.Add(new BoundingBoxInfo
                        {
                            Label = "Person",
                            Confidence = 0.92,
                            X = 0.25f,
                            Y = 0.30f,
                            Width = 0.18f,
                            Height = 0.45f,
                            ColorHex = "#38EF7D"
                        });
                    }
                    else if (label.Equals("Vehicle", StringComparison.OrdinalIgnoreCase))
                    {
                        detected.Add(new BoundingBoxInfo
                        {
                            Label = "Vehicle (Car)",
                            Confidence = 0.88,
                            X = 0.58f,
                            Y = 0.40f,
                            Width = 0.32f,
                            Height = 0.35f,
                            ColorHex = "#00B4DB"
                        });
                    }
                    else if (label.Equals("Face", StringComparison.OrdinalIgnoreCase))
                    {
                        detected.Add(new BoundingBoxInfo
                        {
                            Label = "Face ID",
                            Confidence = 0.95,
                            X = 0.28f,
                            Y = 0.32f,
                            Width = 0.10f,
                            Height = 0.12f,
                            ColorHex = "#FF512F"
                        });
                    }
                }
            }

            return detected;
        }
    }
}
