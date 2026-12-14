using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Sillet.App.ViewModels;

namespace Sillet.Mobile.UI
{
    public partial class TutorialLayer : UserControl
    {
        private const double BlobSize = 168;
        private const double SubtitleRoom = 210;

        private TutorialViewModel model;
        private DispatcherTimer glide;
        private DateTime glideStart;
        private Point glideFrom;
        private Point glideTo;
        private bool placed;

        public TutorialLayer()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            SizeChanged += (sender, args) =>
            {
                if (model != null && model.IsPlaying) Place(false);
            };
        }

        public Func<string, Control> Lookup { get; set; }

        private void OnDataContextChanged(object sender, EventArgs e)
        {
            if (model != null) model.PropertyChanged -= OnModelChanged;
            model = DataContext as TutorialViewModel;
            if (model != null) model.PropertyChanged += OnModelChanged;
        }

        private void OnModelChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(TutorialViewModel.IsPlaying))
            {
                if (model.IsPlaying)
                {
                    placed = false;
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => Place(false), DispatcherPriority.Loaded);
                }
            }
            else if (e.PropertyName == nameof(TutorialViewModel.Anchor))
            {
                if (model.IsPlaying) Avalonia.Threading.Dispatcher.UIThread.Post(() => Place(true), DispatcherPriority.Loaded);
            }
        }

        private void OnBlobTapped(object sender, TappedEventArgs e)
        {
            e.Handled = true;
            if (model != null) model.CloseCommand.Execute(null);
        }

        private void OnDimTapped(object sender, TappedEventArgs e)
        {
            e.Handled = true;
            if (model != null) model.NextCommand.Execute(null);
        }

        private void OnBlobVanished(object sender, EventArgs e)
        {
            if (model != null) model.Finish();
        }

        private Rect? AreaOf(string name)
        {
            var finder = Lookup;
            var element = finder == null ? null : finder(name);
            if (element == null || !element.IsEffectivelyVisible || element.Bounds.Width <= 0) return null;
            var origin = element.TranslatePoint(new Point(0, 0), this);
            if (origin == null) return null;
            return new Rect(origin.Value, element.Bounds.Size);
        }

        private Point TargetFor(string anchor)
        {
            var width = Bounds.Width;
            var height = Bounds.Height;
            var target = new Point(width / 2, height * 0.38);
            var profile = AreaOf("ProfileButton");
            var bell = AreaOf("BellButton");
            switch (anchor)
            {
                case "profile":
                    if (profile != null) target = new Point(profile.Value.Left + BlobSize / 2 + 10, profile.Value.Bottom + BlobSize / 2 + 12);
                    break;
                case "bell":
                    if (bell != null) target = new Point(bell.Value.Right - BlobSize / 2 - 10, bell.Value.Bottom + BlobSize / 2 + 12);
                    break;
                case "navBottom":
                    target = new Point(width / 2, height - SubtitleRoom - BlobSize / 2 + 20);
                    break;
                case "center":
                    target = new Point(width / 2, height * 0.4);
                    break;
            }
            var minX = BlobSize / 2 + 6;
            var maxX = Math.Max(minX, width - BlobSize / 2 - 6);
            var minY = BlobSize / 2 + 6;
            var maxY = Math.Max(minY, height - SubtitleRoom - BlobSize / 2 + 30);
            return new Point(Math.Min(maxX, Math.Max(minX, target.X)), Math.Min(maxY, Math.Max(minY, target.Y)));
        }

        private void Place(bool animate)
        {
            if (model == null || Bounds.Width <= 0) return;
            var target = TargetFor(model.Anchor);
            var destination = new Point(target.X - BlobSize / 2, target.Y - BlobSize / 2);
            if (glide != null) glide.Stop();
            if (!animate || !placed)
            {
                Canvas.SetLeft(Blob, destination.X);
                Canvas.SetTop(Blob, destination.Y);
                placed = true;
                return;
            }
            glideFrom = new Point(Canvas.GetLeft(Blob), Canvas.GetTop(Blob));
            glideTo = destination;
            glideStart = DateTime.UtcNow;
            if (glide == null)
            {
                glide = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
                glide.Tick += OnGlide;
            }
            glide.Start();
            Blob.Hop();
        }

        private void OnGlide(object sender, EventArgs e)
        {
            var progress = (DateTime.UtcNow - glideStart).TotalMilliseconds / 850.0;
            if (progress >= 1)
            {
                progress = 1;
                glide.Stop();
            }
            var eased = progress < 0.5 ? 4 * progress * progress * progress : 1 - Math.Pow(-2 * progress + 2, 3) / 2;
            Canvas.SetLeft(Blob, glideFrom.X + (glideTo.X - glideFrom.X) * eased);
            Canvas.SetTop(Blob, glideFrom.Y + (glideTo.Y - glideFrom.Y) * eased);
        }
    }
}
