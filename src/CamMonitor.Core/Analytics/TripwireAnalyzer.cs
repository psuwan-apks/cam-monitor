using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using CamMonitor.Core.Models;

namespace CamMonitor.Core.Analytics
{
    public class TripwireAnalyzer
    {
        private readonly ConcurrentDictionary<int, int> _crossingCounters = new ConcurrentDictionary<int, int>();
        private readonly ConcurrentDictionary<int, DateTime> _lastCrossingTimes = new ConcurrentDictionary<int, DateTime>();

        public (bool crossed, int totalCount) Process(int cameraId, Image<Rgba32> frame, AiConfig config, List<BoundingBoxInfo> boundingBoxes)
        {
            if (!config.EnableTripwire) return (false, config.TotalTripwireCrossings);

            int currentTotal = _crossingCounters.GetOrAdd(cameraId, config.TotalTripwireCrossings);
            DateTime lastCross = _lastCrossingTimes.GetOrAdd(cameraId, DateTime.MinValue);

            bool newlyCrossed = false;

            // Check if any object intersects the virtual tripwire line
            double lineY = (config.TripwireStartY + config.TripwireEndY) / 2.0;

            foreach (var box in boundingBoxes)
            {
                double objCenterY = box.Y + (box.Height / 2.0);
                double objCenterX = box.X + (box.Width / 2.0);

                if (objCenterX >= config.TripwireStartX && objCenterX <= config.TripwireEndX)
                {
                    if (Math.Abs(objCenterY - lineY) < 0.08)
                    {
                        if ((DateTime.UtcNow - lastCross).TotalSeconds > 2.0)
                        {
                            newlyCrossed = true;
                            currentTotal++;
                            _crossingCounters[cameraId] = currentTotal;
                            _lastCrossingTimes[cameraId] = DateTime.UtcNow;
                            break;
                        }
                    }
                }
            }

            return (newlyCrossed, currentTotal);
        }
    }
}
