using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Sillet.App.ViewModels;

namespace Sillet.App.Views
{
    public partial class TutorialLayer : UserControl
    {
        private const double BlobSize = 240;
        private const double SubtitleRoom = 170;

        private TutorialViewModel model;
        private Window window;
        private bool placed;

        public TutorialLayer()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            SizeChanged += (sender, args) =>
            {
                if (model != null && model.IsPlaying) Place(false);
            };
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            window = Window.GetWindow(this);
            if (window != null) window.PreviewKeyDown += OnWindowKey;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (window != null) window.PreviewKeyDown -= OnWindowKey;
            window = null;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (model != null) model.PropertyChanged -= OnModelChanged;
            model = e.NewValue as TutorialViewModel;
            if (model != null) model.PropertyChanged += OnModelChanged;
        }

        private void OnModelChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(TutorialViewModel.IsPlaying))
            {
                if (model.IsPlaying)
                {
                    placed = false;
                    Dispatcher.BeginInvoke(new Action(() => Place(false)), DispatcherPriority.Loaded);
                }
            }
            else if (e.PropertyName == nameof(TutorialViewModel.Anchor))
            {
                if (model.IsPlaying) Dispatcher.BeginInvoke(new Action(() => Place(true)), DispatcherPriority.Loaded);
            }
        }

        private void OnBlobClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (model != null) model.CloseCommand.Execute(null);
        }

        private void OnDimClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (model != null) model.NextCommand.Execute(null);
        }

        private void OnBlobVanished(object sender, EventArgs e)
        {
            if (model != null) model.Finish();
        }

        private void OnWindowKey(object sender, KeyEventArgs e)
        {
            if (model == null || !model.IsActive) return;
            if (model.IsOffer)
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    model.SkipCommand.Execute(null);
                }
                return;
            }
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                model.CloseCommand.Execute(null);
            }
            else if (e.Key == Key.Right || e.Key == Key.Space || e.Key == Key.Enter)
            {
                e.Handled = true;
                model.NextCommand.Execute(null);
            }
        }

        private Rect AreaOf(string name)
        {
            if (window == null) return Rect.Empty;
            var element = window.FindName(name) as FrameworkElement;
            if (element == null || !element.IsVisible || element.ActualWidth <= 0) return Rect.Empty;
            var corner = element.TranslatePoint(new Point(0, 0), this);
            return new Rect(corner.X, corner.Y, element.ActualWidth, element.ActualHeight);
        }

        private Point TargetFor(string anchor)
        {
            var width = ActualWidth;
            var height = ActualHeight;
            var center = new Point(width / 2, height / 2 - 50);
            Point target = center;
            Rect nav = AreaOf("NavPanel");
            Rect page = AreaOf("PageHost");
            Rect profile = AreaOf("ProfileButton");
            Rect bell = AreaOf("BellButton");
            switch (anchor)
            {
                case "page":
                    if (!page.IsEmpty) target = new Point(page.Right - BlobSize / 2 - 20, page.Bottom - SubtitleRoom - BlobSize / 2);
                    break;
                case "nav":
                    if (!nav.IsEmpty) target = new Point(nav.Right + BlobSize / 2 + 10, nav.Top + nav.Height * 0.38);
                    break;
                case "profile":
                    if (!profile.IsEmpty) target = new Point(profile.Right + BlobSize / 2 + 20, profile.Bottom + 90);
                    break;
                case "bell":
                    if (!bell.IsEmpty) target = new Point(bell.Left - BlobSize / 2 + 40, bell.Bottom + BlobSize / 2 + 12);
                    break;
                case "navBottom":
                    if (!nav.IsEmpty) target = new Point(nav.Right + BlobSize / 2 + 10, nav.Bottom - SubtitleRoom - 40);
                    break;
            }
            var minX = BlobSize / 2 + 8;
            var maxX = Math.Max(minX, width - BlobSize / 2 - 8);
            var minY = BlobSize / 2 + 8;
            var maxY = Math.Max(minY, height - SubtitleRoom - BlobSize / 2 + 30);
            return new Point(Math.Min(maxX, Math.Max(minX, target.X)), Math.Min(maxY, Math.Max(minY, target.Y)));
        }

        private void Place(bool animate)
        {
            if (model == null || ActualWidth <= 0) return;
            var target = TargetFor(model.Anchor);
            var left = target.X - BlobSize / 2;
            var top = target.Y - BlobSize / 2;
            if (!animate || !placed)
            {
                BlobMove.BeginAnimation(TranslateTransform.XProperty, null);
                BlobMove.BeginAnimation(TranslateTransform.YProperty, null);
                BlobMove.X = left;
                BlobMove.Y = top;
                placed = true;
                return;
            }
            var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
            var duration = new Duration(TimeSpan.FromMilliseconds(850));
            BlobMove.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(left, duration) { EasingFunction = ease });
            BlobMove.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(top, duration) { EasingFunction = ease });
            Blob.Hop();
        }
    }
}
