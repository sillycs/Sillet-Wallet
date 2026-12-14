// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sillet.App.Controls
{
    public static class WallpaperTone
    {
        public static int[] Average(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(path);
                bitmap.DecodePixelWidth = 128;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
                var width = converted.PixelWidth;
                var height = converted.PixelHeight;
                var stride = width * 4;
                var pixels = new byte[stride * height];
                converted.CopyPixels(pixels, stride, 0);
                double red = 0, green = 0, blue = 0, weight = 0;
                double plainRed = 0, plainGreen = 0, plainBlue = 0, plainWeight = 0;
                var histogram = new int[256];
                var counted = 0;
                for (int i = 0; i + 3 < pixels.Length; i += 4)
                {
                    double alpha = pixels[i + 3] / 255.0;
                    if (alpha < 0.05) continue;
                    double b = pixels[i], g = pixels[i + 1], r = pixels[i + 2];
                    var high = Math.Max(r, Math.Max(g, b));
                    var low = Math.Min(r, Math.Min(g, b));
                    var saturation = high < 1 ? 0 : (high - low) / high;
                    var share = alpha * (0.1 + saturation);
                    red += r * share;
                    green += g * share;
                    blue += b * share;
                    weight += share;
                    plainRed += r * alpha;
                    plainGreen += g * alpha;
                    plainBlue += b * alpha;
                    plainWeight += alpha;
                    var luma = (int)Math.Round(0.2126 * r + 0.7152 * g + 0.0722 * b);
                    histogram[Math.Max(0, Math.Min(255, luma))]++;
                    counted++;
                }
                if (plainWeight < 1 || counted == 0) return null;
                var darkEdge = Percentile(histogram, counted, 0.1);
                var lightEdge = Percentile(histogram, counted, 0.9);
                var mixRed = (red / weight) * 0.65 + (plainRed / plainWeight) * 0.35;
                var mixGreen = (green / weight) * 0.65 + (plainGreen / plainWeight) * 0.35;
                var mixBlue = (blue / weight) * 0.65 + (plainBlue / plainWeight) * 0.35;
                return new[] { (int)mixRed, (int)mixGreen, (int)mixBlue, darkEdge, lightEdge };
            }
            catch (Exception ex) when (ex is IOException || ex is NotSupportedException || ex is InvalidOperationException || ex is UriFormatException || ex is FileFormatException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static int Percentile(int[] histogram, int total, double fraction)
        {
            var target = total * fraction;
            var running = 0;
            for (int level = 0; level < histogram.Length; level++)
            {
                running += histogram[level];
                if (running >= target) return level;
            }
            return 255;
        }
    }
}
