using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Sillet.App.Controls
{
    public static class PopupAnchor
    {
        public static readonly DependencyProperty FollowProperty = DependencyProperty.RegisterAttached(
            "Follow", typeof(bool), typeof(PopupAnchor), new PropertyMetadata(false, OnFollowChanged));
        private static readonly DependencyProperty watcherProperty = DependencyProperty.RegisterAttached(
            "Watcher", typeof(ScrollChangedEventHandler), typeof(PopupAnchor));
        private static readonly DependencyProperty viewerProperty = DependencyProperty.RegisterAttached(
            "Viewer", typeof(ScrollViewer), typeof(PopupAnchor));

        public static bool GetFollow(DependencyObject d) { return (bool)d.GetValue(FollowProperty); }
        public static void SetFollow(DependencyObject d, bool value) { d.SetValue(FollowProperty, value); }

        private static void OnFollowChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var popup = d as Popup;
            if (popup == null) return;
            popup.Opened -= OnOpened;
            popup.Closed -= OnClosed;
            if (!(e.NewValue is bool) || !(bool)e.NewValue) return;
            popup.Opened += OnOpened;
            popup.Closed += OnClosed;
        }

        private static void OnOpened(object sender, EventArgs e)
        {
            var popup = (Popup)sender;
            var target = popup.PlacementTarget as FrameworkElement;
            if (target == null) return;
            var viewer = FindViewer(target);
            if (viewer == null) return;
            ScrollChangedEventHandler watcher = (source, args) => Follow(popup, target, viewer);
            viewer.ScrollChanged += watcher;
            popup.SetValue(watcherProperty, watcher);
            popup.SetValue(viewerProperty, viewer);
        }

        private static void OnClosed(object sender, EventArgs e)
        {
            var popup = (Popup)sender;
            var viewer = popup.GetValue(viewerProperty) as ScrollViewer;
            var watcher = popup.GetValue(watcherProperty) as ScrollChangedEventHandler;
            if (viewer != null && watcher != null) viewer.ScrollChanged -= watcher;
            popup.ClearValue(watcherProperty);
            popup.ClearValue(viewerProperty);
        }

        private static void Follow(Popup popup, FrameworkElement target, ScrollViewer viewer)
        {
            if (!popup.IsOpen) return;
            if (isOutOfView(viewer, target))
            {
                popup.IsOpen = false;
                return;
            }
            var offset = popup.HorizontalOffset;
            popup.HorizontalOffset = offset + 1;
            popup.HorizontalOffset = offset;
        }

        private static bool isOutOfView(ScrollViewer viewer, FrameworkElement target)
        {
            if (!target.IsDescendantOf(viewer)) return true;
            var origin = target.TranslatePoint(new Point(0, 0), viewer);
            return origin.Y < 0 || origin.Y + target.ActualHeight > viewer.ViewportHeight;
        }

        private static ScrollViewer FindViewer(DependencyObject start)
        {
            var current = VisualTreeHelper.GetParent(start);
            while (current != null)
            {
                var viewer = current as ScrollViewer;
                if (viewer != null) return viewer;
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }
    }
}
