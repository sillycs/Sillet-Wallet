using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Sillet.Mobile.UI
{
    public sealed class BlobSprite : Control
    {
        private const int FrameSize = 48;
        private const int Columns = 6;

        public static readonly StyledProperty<string> PoseProperty = AvaloniaProperty.Register<BlobSprite, string>(nameof(Pose), "idle");
        public static readonly StyledProperty<double> ScaleProperty = AvaloniaProperty.Register<BlobSprite, double>(nameof(Scale), 3.0);

        private static readonly Dictionary<string, SpriteClip> Clips = BuildClips();
        private static Bitmap sheet;

        private readonly DispatcherTimer timer;
        private SpriteClip clip;
        private int position;
        private string returnTo;
        private bool gone;

        static BlobSprite()
        {
            PoseProperty.Changed.AddClassHandler<BlobSprite>((sprite, args) => sprite.Play(sprite.Pose));
            ScaleProperty.Changed.AddClassHandler<BlobSprite>((sprite, args) =>
            {
                sprite.InvalidateMeasure();
                sprite.InvalidateVisual();
            });
        }

        public BlobSprite()
        {
            RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
            timer = new DispatcherTimer();
            timer.Tick += OnTick;
        }

        public event EventHandler Vanished;

        public string Pose
        {
            get { return GetValue(PoseProperty); }
            set { SetValue(PoseProperty, value); }
        }

        public double Scale
        {
            get { return GetValue(ScaleProperty); }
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

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            if (clip == null) Play(Pose);
            else if (!gone) timer.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            timer.Stop();
            base.OnDetachedFromVisualTree(e);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            return new Size(FrameSize * Scale, FrameSize * Scale);
        }

        public override void Render(DrawingContext context)
        {
            var bitmap = Sheet();
            if (bitmap == null || clip == null || gone) return;
            var frame = clip.Frames[Math.Min(position, clip.Frames.Length - 1)];
            var source = new Rect((frame % Columns) * FrameSize, (frame / Columns) * FrameSize, FrameSize, FrameSize);
            context.DrawImage(bitmap, source, new Rect(0, 0, FrameSize * Scale, FrameSize * Scale));
        }

        private static Bitmap Sheet()
        {
            if (sheet != null) return sheet;
            try
            {
                using (var stream = AssetLoader.Open(new Uri("avares://Sillet.Mobile/Assets/silletblob.png")))
                {
                    sheet = new Bitmap(stream);
                }
            }
            catch (Exception)
            {
                sheet = null;
            }
            return sheet;
        }

        private void Play(string name)
        {
            SpriteClip next;
            if (string.IsNullOrEmpty(name) || !Clips.TryGetValue(name, out next)) next = Clips["idle"];
            if (next.Name != "hop") returnTo = null;
            gone = false;
            clip = next;
            position = 0;
            timer.Interval = TimeSpan.FromMilliseconds(clip.Milliseconds);
            if (VisualRoot != null) timer.Start();
            InvalidateVisual();
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (clip == null || !IsEffectivelyVisible) return;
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
            InvalidateVisual();
        }

        private void Finished()
        {
            var done = clip;
            if (done.Name == "vanish")
            {
                timer.Stop();
                gone = true;
                InvalidateVisual();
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
