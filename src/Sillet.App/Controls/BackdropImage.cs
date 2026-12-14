// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Sillet.App.Controls
{
    public sealed class BackdropImage : Image
    {
        public static readonly DependencyProperty FilePathProperty = DependencyProperty.Register(
            "FilePath", typeof(string), typeof(BackdropImage), new PropertyMetadata(null, OnFilePathChanged));

        private ObjectAnimationUsingKeyFrames animation;

        public BackdropImage()
        {
            IsVisibleChanged += (sender, args) => UpdatePlayback();
        }

        public string FilePath
        {
            get { return (string)GetValue(FilePathProperty); }
            set { SetValue(FilePathProperty, value); }
        }

        private static void OnFilePathChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((BackdropImage)d).Load(e.NewValue as string);
        }

        private void Load(string path)
        {
            BeginAnimation(SourceProperty, null);
            animation = null;
            Source = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try
            {
                var bytes = File.ReadAllBytes(path);
                if (bytes.Length > 4 && bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46)
                {
                    var frames = DecodeGif(bytes);
                    if (frames.Count > 1)
                    {
                        animation = BuildAnimation(frames);
                        UpdatePlayback();
                        return;
                    }
                    if (frames.Count == 1)
                    {
                        Source = frames[0].Picture;
                        return;
                    }
                }
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.StreamSource = new MemoryStream(bytes);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();
                Source = bitmap;
            }
            catch (Exception ex) when (ex is IOException || ex is NotSupportedException || ex is InvalidOperationException || ex is FileFormatException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is OutOfMemoryException)
            {
                Source = null;
            }
        }

        private void UpdatePlayback()
        {
            if (animation == null) return;
            BeginAnimation(SourceProperty, IsVisible ? animation : null);
        }

        private static ObjectAnimationUsingKeyFrames BuildAnimation(List<GifFrame> frames)
        {
            var result = new ObjectAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
            var position = TimeSpan.Zero;
            foreach (var frame in frames)
            {
                result.KeyFrames.Add(new DiscreteObjectKeyFrame(frame.Picture, KeyTime.FromTimeSpan(position)));
                position += frame.Delay;
            }
            result.Duration = new Duration(position);
            return result;
        }

        private sealed class GifFrame
        {
            public BitmapSource Picture;
            public TimeSpan Delay;
        }

        private static List<GifFrame> DecodeGif(byte[] bytes)
        {
            var result = new List<GifFrame>();
            var decoder = new GifBitmapDecoder(new MemoryStream(bytes), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count == 0) return result;
            var screen = decoder.Metadata;
            int width = ReadNumber(screen, "/logscrdesc/Width", decoder.Frames[0].PixelWidth);
            int height = ReadNumber(screen, "/logscrdesc/Height", decoder.Frames[0].PixelHeight);
            if (width <= 0 || height <= 0) return result;

            double scale = 1;
            if (width > 1280) scale = 1280.0 / width;
            var maxBytes = 150.0 * 1024 * 1024;
            var frameBytes = width * scale * height * scale * 4;
            var frameLimit = Math.Max(2, (int)(maxBytes / Math.Max(1, frameBytes)));
            var count = Math.Min(decoder.Frames.Count, Math.Min(frameLimit, 400));
            var targetWidth = Math.Max(1, (int)Math.Round(width * scale));
            var targetHeight = Math.Max(1, (int)Math.Round(height * scale));
            var fullRect = new Rect(0, 0, targetWidth, targetHeight);

            BitmapSource baseFrame = null;
            for (int i = 0; i < count; i++)
            {
                var frame = decoder.Frames[i];
                var meta = frame.Metadata as BitmapMetadata;
                int left = ReadNumber(meta, "/imgdesc/Left", 0);
                int top = ReadNumber(meta, "/imgdesc/Top", 0);
                int frameWidth = ReadNumber(meta, "/imgdesc/Width", frame.PixelWidth);
                int frameHeight = ReadNumber(meta, "/imgdesc/Height", frame.PixelHeight);
                int delayHundredths = ReadNumber(meta, "/grctlext/Delay", 10);
                int disposal = ReadNumber(meta, "/grctlext/Disposal", 0);
                var delay = TimeSpan.FromMilliseconds(delayHundredths <= 1 ? 100 : delayHundredths * 10);
                var frameRect = new Rect(left * scale, top * scale, frameWidth * scale, frameHeight * scale);

                var composed = Compose(baseFrame, frame, fullRect, frameRect, targetWidth, targetHeight, false);
                result.Add(new GifFrame { Picture = composed, Delay = delay });

                if (disposal == 2) baseFrame = Compose(composed, null, fullRect, frameRect, targetWidth, targetHeight, true);
                else if (disposal != 3) baseFrame = composed;
            }
            return result;
        }

        private static BitmapSource Compose(BitmapSource below, BitmapSource frame, Rect fullRect, Rect frameRect, int width, int height, bool clearFrameArea)
        {
            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
            {
                if (below != null)
                {
                    if (clearFrameArea)
                    {
                        var clip = Geometry.Combine(new RectangleGeometry(fullRect), new RectangleGeometry(frameRect), GeometryCombineMode.Exclude, null);
                        context.PushClip(clip);
                        context.DrawImage(below, fullRect);
                        context.Pop();
                    }
                    else
                    {
                        context.DrawImage(below, fullRect);
                    }
                }
                if (frame != null) context.DrawImage(frame, frameRect);
            }
            var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            target.Render(visual);
            target.Freeze();
            return target;
        }

        private static int ReadNumber(BitmapMetadata meta, string query, int fallback)
        {
            if (meta == null) return fallback;
            try
            {
                var value = meta.GetQuery(query);
                if (value == null) return fallback;
                return Convert.ToInt32(value);
            }
            catch (Exception ex) when (ex is NotSupportedException || ex is InvalidCastException || ex is FormatException || ex is OverflowException || ex is InvalidOperationException)
            {
                return fallback;
            }
        }

        private static int ReadNumber(ImageMetadata meta, string query, int fallback)
        {
            return ReadNumber(meta as BitmapMetadata, query, fallback);
        }
    }
}
