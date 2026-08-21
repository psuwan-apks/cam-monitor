using System;
using System.IO;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;

namespace CamMonitor.Core.Services
{
    public class SyntheticStreamGenerator
    {
        public static Image<Rgba32> GenerateFrame(string mode, int width = 640, int height = 360, long frameIndex = 0)
        {
            var image = new Image<Rgba32>(width, height);
            double timeSec = frameIndex * 0.1;

            image.Mutate(ctx =>
            {
                if (mode.Contains("colorbars"))
                {
                    DrawColorBars(ctx, width, height, frameIndex);
                }
                else if (mode.Contains("motion"))
                {
                    DrawMotionScene(ctx, width, height, timeSec, frameIndex);
                }
                else if (mode.Contains("ai-traffic"))
                {
                    DrawTrafficScene(ctx, width, height, timeSec, frameIndex);
                }
                else if (mode.Contains("tripwire"))
                {
                    DrawTripwireScene(ctx, width, height, timeSec, frameIndex);
                }
                else
                {
                    DrawGenericGrid(ctx, width, height, frameIndex);
                }

                // Top Overlay Bar (Camera OSD - On Screen Display)
                ctx.Fill(Color.FromRgba(0, 0, 0, 180), new RectangleF(0, 0, width, 32));
                ctx.Fill(Color.FromRgba(0, 0, 0, 150), new RectangleF(0, height - 24, width, 24));
            });

            return image;
        }

        private static void DrawColorBars(IImageProcessingContext ctx, int width, int height, long frameIndex)
        {
            Color[] bars = new[] { Color.White, Color.Yellow, Color.Cyan, Color.Green, Color.Magenta, Color.Red, Color.Blue };
            int barWidth = width / bars.Length;

            ctx.Fill(Color.DarkSlateGray);
            for (int i = 0; i < bars.Length; i++)
            {
                int x = i * barWidth;
                int w = (i == bars.Length - 1) ? (width - x) : barWidth;
                ctx.Fill(bars[i], new RectangleF(x, 0, w, (int)(height * 0.7)));
            }

            // Bottom gradient strip
            int offset = (int)((frameIndex * 5) % width);
            ctx.Fill(Color.FromRgba(0, 255, 200, 200), new RectangleF(offset, (int)(height * 0.7), 40, (int)(height * 0.3)));
        }

        private static void DrawMotionScene(IImageProcessingContext ctx, int width, int height, double timeSec, long frameIndex)
        {
            // Background Security Hallway
            ctx.Fill(Color.FromRgb(20, 24, 33));

            // Motion Object 1 (Oscillating box)
            float obj1X = (float)((Math.Sin(timeSec * 1.5) + 1.0) / 2.0 * (width - 120) + 40);
            float obj1Y = (float)(height * 0.5 + Math.Sin(timeSec * 3.0) * 15.0);

            ctx.Fill(Color.FromRgb(235, 87, 87), new RectangleF(obj1X, obj1Y, 60, 90));
            ctx.Draw(Color.White, 2, new RectangleF(obj1X, obj1Y, 60, 90));

            // Secondary subtle motion
            if ((frameIndex / 25) % 2 == 0)
            {
                float sparkX = (float)(width * 0.7 + Math.Sin(timeSec * 5) * 20);
                ctx.Fill(Color.Yellow, new EllipsePolygon(sparkX, height * 0.3f, 12, 12));
            }
        }

        private static void DrawTrafficScene(IImageProcessingContext ctx, int width, int height, double timeSec, long frameIndex)
        {
            // Asphalt road background
            ctx.Fill(Color.FromRgb(30, 35, 45));

            // Lane markers
            for (int y = 0; y < height; y += 40)
            {
                int dashY = (y + (int)(timeSec * 80)) % height;
                ctx.Fill(Color.Yellow, new RectangleF(width * 0.5f - 4, dashY, 8, 20));
            }

            // Moving Vehicle 1 (Top to bottom)
            float car1Y = (float)((timeSec * 120) % (height + 100) - 80);
            ctx.Fill(Color.FromRgb(45, 156, 219), new RectangleF(width * 0.25f, car1Y, 50, 80));

            // Moving Vehicle 2 (Bottom to top)
            float car2Y = (float)(height - ((timeSec * 150) % (height + 100) - 80));
            ctx.Fill(Color.FromRgb(242, 153, 74), new RectangleF(width * 0.65f, car2Y, 60, 95));

            // Pedestrian
            float pedX = (float)((Math.Cos(timeSec * 0.8) + 1.0) / 2.0 * (width - 100) + 50);
            ctx.Fill(Color.FromRgb(111, 207, 151), new EllipsePolygon(pedX, height * 0.85f, 15, 15));
        }

        private static void DrawTripwireScene(IImageProcessingContext ctx, int width, int height, double timeSec, long frameIndex)
        {
            ctx.Fill(Color.FromRgb(15, 20, 28));

            // Doorway outline
            ctx.Draw(Color.FromRgba(100, 110, 130, 200), 3, new RectangleF(width * 0.2f, height * 0.15f, width * 0.6f, height * 0.8f));

            // Moving target crossing tripwire zone
            float walkerX = (float)((timeSec * 80) % (width + 60) - 30);
            float walkerY = height * 0.45f;

            ctx.Fill(Color.FromRgb(187, 107, 217), new RectangleF(walkerX, walkerY, 35, 75));
        }

        private static void DrawGenericGrid(IImageProcessingContext ctx, int width, int height, long frameIndex)
        {
            ctx.Fill(Color.FromRgb(10, 15, 25));
            for (int x = 0; x < width; x += 40)
            {
                ctx.DrawLine(Color.FromRgba(255, 255, 255, 15), 1, new PointF(x, 0), new PointF(x, height));
            }
            for (int y = 0; y < height; y += 40)
            {
                ctx.DrawLine(Color.FromRgba(255, 255, 255, 15), 1, new PointF(0, y), new PointF(width, y));
            }
        }
    }
}
