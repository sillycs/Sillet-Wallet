using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Sillet.App.Controls
{
    public sealed class BlobSprite : Image
    {
        private const int FrameSize = 48;
        private const int Columns = 6;

        public static readonly DependencyProperty PoseProperty = DependencyProperty.Register(
            "Pose", typeof(string), typeof(BlobSprite), new PropertyMetadata("idle", OnPoseChanged));

        public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
            "Scale", typeof(double), typeof(BlobSprite), new PropertyMetadata(3.0, OnScaleChanged));

        private static readonly Dictionary<string, SpriteClip> Clips = BuildClips();
        private static readonly Dictionary<int, ImageSource> FrameCache = new Dictionary<int, ImageSource>();
        private static BitmapImage sheet;

        private readonly DispatcherTimer timer;
        private SpriteClip clip;
        private int position;
        private string returnTo;
        private bool gone;

        public BlobSprite()
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
            Stretch = Stretch.Fill;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            timer = new DispatcherTimer(DispatcherPriority.Render);
            timer.Tick += OnTick;
            IsVisibleChanged += OnVisibleChanged;
            ApplySize();
        }

        public event EventHandler Vanished;

        public string Pose
        {
            get { return (string)GetValue(PoseProperty); }
            set { SetValue(PoseProperty, value); }
        }

        public double Scale
        {
            get { return (double)GetValue(ScaleProperty); }
            set { SetValue(ScaleProperty, value); }
        }

        public void Hop()
        {
            if (clip != null && (clip.Name == "vanish" || clip.Name == "appear")) return;
            var settled = Pose;
            SpriteClip chained;
            while (Clips.TryGetValue(settled, out chained) && chained.Next != null) settled = chained.Next;
            returnTo = settled;
            Play("hop");
        }

        private static void OnPoseChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((BlobSprite)d).Play((string)e.NewValue);
        }

        private static void OnScaleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((BlobSprite)d).ApplySize();
        }

        private void ApplySize()
        {
            Width = FrameSize * Scale;
            Height = FrameSize * Scale;
        }

        private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (gone) return;
            if (IsVisible)
            {
                if (clip == null) Play(Pose);
                else timer.Start();
            }
            else timer.Stop();
        }

        private void Play(string name)
        {
            SpriteClip next;
            if (string.IsNullOrEmpty(name) || !Clips.TryGetValue(name, out next)) next = Clips["idle"];
            if (next.Name != "hop") returnTo = null;
            gone = false;
            clip = next;
            position = 0;
            Source = FrameAt(clip.Frames[0]);
            timer.Interval = TimeSpan.FromMilliseconds(clip.Milliseconds);
            if (IsVisible) timer.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (clip == null) return;
            position++;
            if (position >= clip.Frames.Length)
            {
                if (clip.Loops)
                {
                    position = clip.LoopFrom;
                }
                else
                {
                    Finished();
                    return;
                }
            }
            Source = FrameAt(clip.Frames[position]);
        }

        private void Finished()
        {
            var done = clip;
            if (done.Name == "vanish")
            {
                timer.Stop();
                gone = true;
                Source = null;
                var handler = Vanished;
                if (handler != null) handler(this, EventArgs.Empty);
                return;
            }
            if (done.Name == "hop")
            {
                Play(returnTo ?? Pose);
                return;
            }
            Play(done.Next ?? "idle");
        }

        private static ImageSource FrameAt(int index)
        {
            ImageSource frame;
            if (FrameCache.TryGetValue(index, out frame)) return frame;
            if (sheet == null)
            {
                var loaded = new BitmapImage();
                loaded.BeginInit();
                loaded.UriSource = new Uri("pack://application:,,,/Assets/silletblob.png", UriKind.Absolute);
                loaded.CacheOption = BitmapCacheOption.OnLoad;
                loaded.EndInit();
                loaded.Freeze();
                sheet = loaded;
            }
            var row = index / Columns;
            var column = index % Columns;
            var crop = new CroppedBitmap(sheet, new Int32Rect(column * FrameSize, row * FrameSize, FrameSize, FrameSize));
            crop.Freeze();
            FrameCache[index] = crop;
            return crop;
        }

        private static int[] Frames(params int[] cells)
        {
            var result = new int[cells.Length / 2];
            for (int i = 0; i < result.Length; i++) result[i] = cells[i * 2] * Columns + cells[i * 2 + 1];
            return result;
        }

        private static Dictionary<string, SpriteClip> BuildClips()
        {
            var clips = new Dictionary<string, SpriteClip>();
            clips["idle"] = new SpriteClip("idle", Frames(0, 0, 0, 1, 0, 2, 0, 3), 260, true, 0, null);
            clips["talk"] = new SpriteClip("talk", Frames(1, 0, 1, 1, 1, 2, 1, 3, 2, 0, 2, 1, 2, 2, 2, 3), 120, true, 0, null);
            clips["hop"] = new SpriteClip("hop", Frames(5, 1, 3, 0, 3, 1, 3, 2, 4, 0, 4, 1, 3, 2, 5, 0, 5, 1), 85, false, 0, null);
            clips["happy"] = new SpriteClip("happy", Frames(6, 0, 6, 1, 6, 2, 6, 3), 130, true, 2, null);
            clips["love"] = new SpriteClip("love", Frames(7, 0, 7, 1), 320, true, 0, null);
            clips["appear"] = new SpriteClip("appear", Frames(8, 4, 8, 3, 8, 2, 8, 1, 8, 0), 110, false, 0, "talk");
            clips["vanish"] = new SpriteClip("vanish", Frames(8, 0, 8, 1, 8, 2, 8, 3, 8, 4), 110, false, 0, null);
            clips["cap"] = new SpriteClip("cap", Frames(9, 0, 9, 1, 9, 2, 9, 3), 220, false, 0, "explain");
            clips["explain"] = new SpriteClip("explain", Frames(10, 0, 10, 1, 10, 2, 10, 3), 260, true, 0, null);
            clips["shield"] = new SpriteClip("shield", Frames(11, 0, 11, 1, 11, 2, 11, 3, 11, 4, 12, 0, 12, 1), 200, true, 5, null);
            return clips;
        }

        private sealed class SpriteClip
        {
            public SpriteClip(string name, int[] frames, int milliseconds, bool loops, int loopFrom, string next)
            {
                Name = name;
                Frames = frames;
                Milliseconds = milliseconds;
                Loops = loops;
                LoopFrom = loopFrom;
                Next = next;
            }

            public string Name { get; }
            public int[] Frames { get; }
            public int Milliseconds { get; }
            public bool Loops { get; }
            public int LoopFrom { get; }
            public string Next { get; }
        }
    }
}
