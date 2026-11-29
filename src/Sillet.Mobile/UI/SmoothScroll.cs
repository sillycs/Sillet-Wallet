// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;

namespace Sillet.Mobile.UI
{
    public sealed class SmoothScroll
    {
        public static readonly AttachedProperty<bool> IsEnabledProperty =
            AvaloniaProperty.RegisterAttached<SmoothScroll, ScrollViewer, bool>("IsEnabled");

        private static readonly ConditionalWeakTable<ScrollViewer, Fling> Flings = new ConditionalWeakTable<ScrollViewer, Fling>();

        static SmoothScroll()
        {
            IsEnabledProperty.Changed.AddClassHandler<ScrollViewer, bool>((viewer, e) =>
            {
                if (e.NewValue.GetValueOrDefault()) Attach(viewer);
            });
            Gestures.ScrollGestureEvent.AddClassHandler<ScrollContentPresenter>(OnPresenterScroll, RoutingStrategies.Bubble, true);
        }

        private SmoothScroll()
        {
        }

        public static bool GetIsEnabled(ScrollViewer viewer)
        {
            return viewer.GetValue(IsEnabledProperty);
        }

        public static void SetIsEnabled(ScrollViewer viewer, bool value)
        {
            viewer.SetValue(IsEnabledProperty, value);
        }

        public static void Install(Application app)
        {
            if (app == null || !OperatingSystem.IsAndroid()) return;
            var style = new Style(x => x.OfType<ScrollViewer>());
            style.Setters.Add(new Setter(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden));
            style.Setters.Add(new Setter(IsEnabledProperty, true));
            app.Styles.Add(style);
        }

        private static void Attach(ScrollViewer viewer)
        {
            if (viewer.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled) return;
            Fling existing;
            if (Flings.TryGetValue(viewer, out existing)) return;
            Flings.Add(viewer, new Fling(viewer));
        }

        private static void OnPresenterScroll(ScrollContentPresenter presenter, ScrollGestureEventArgs e)
        {
            var viewer = presenter.TemplatedParent as ScrollViewer;
            Fling fling;
            if (viewer == null || !Flings.TryGetValue(viewer, out fling) || !fling.Owns(e.Id)) return;
            e.Handled = true;
            e.ShouldEndScrollGesture = true;
        }

        private sealed class Fling
        {
            private const double Decay = 1.9;
            private const double MinVelocity = 60;
            private const double MaxVelocity = 9000;
            private const double StopVelocity = 18;
            private const double CatchVelocity = 150;

            private readonly ScrollViewer _viewer;
            private readonly Stopwatch _clock = Stopwatch.StartNew();
            private int _owned;
            private bool _running;
            private int _generation;
            private double _velocity;
            private double _speed;
            private double _origin;
            private double _lead;
            private double _startedAt;
            private TimeSpan? _firstFrame;

            public Fling(ScrollViewer viewer)
            {
                _viewer = viewer;
                viewer.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, true);
                viewer.AddHandler(Gestures.ScrollGestureInertiaStartingEvent, OnInertia, RoutingStrategies.Bubble, true);
                viewer.DetachedFromVisualTree += (s, e) => Stop();
            }

            public bool Owns(int id)
            {
                return _owned != 0 && id == _owned;
            }

            private void OnPressed(object sender, PointerPressedEventArgs e)
            {
                if (e.Pointer.Type == PointerType.Mouse || !_running) return;
                var fast = Math.Abs(_speed) > CatchVelocity;
                Stop();
                if (fast) e.Handled = true;
            }

            private void OnInertia(object sender, ScrollGestureInertiaStartingEventArgs e)
            {
                var source = e.Source as StyledElement;
                if (source == null || !ReferenceEquals(source.TemplatedParent, _viewer)) return;
                var velocity = e.Inertia.Y;
                if (double.IsNaN(velocity) || Math.Abs(velocity) < MinVelocity || Math.Abs(velocity) < Math.Abs(e.Inertia.X)) return;
                var top = TopLevel.GetTopLevel(_viewer);
                if (top == null) return;
                _owned = e.Id;
                _velocity = Math.Max(-MaxVelocity, Math.Min(MaxVelocity, velocity));
                _speed = _velocity;
                _origin = _viewer.Offset.Y;
                _firstFrame = null;
                _startedAt = _clock.Elapsed.TotalSeconds;
                _running = true;
                var generation = ++_generation;
                top.RequestAnimationFrame(time => Frame(top, generation, time));
            }

            private void Frame(TopLevel top, int generation, TimeSpan time)
            {
                if (!_running || generation != _generation) return;
                if (_firstFrame == null)
                {
                    _firstFrame = time;
                    _lead = Math.Min(1.0 / 30, Math.Max(0, _clock.Elapsed.TotalSeconds - _startedAt));
                }
                var t = _lead + (time - _firstFrame.Value).TotalSeconds;
                var fade = Math.Exp(-Decay * t);
                _speed = _velocity * fade;
                var target = _origin + _velocity / Decay * (1 - fade);
                var max = Math.Max(0, _viewer.Extent.Height - _viewer.Viewport.Height);
                var clamped = Math.Max(0, Math.Min(max, target));
                var offset = _viewer.Offset;
                if (Math.Abs(clamped - offset.Y) > 0.01) _viewer.SetCurrentValue(ScrollViewer.OffsetProperty, new Vector(offset.X, clamped));
                if (clamped != target || Math.Abs(_speed) < StopVelocity)
                {
                    _running = false;
                    return;
                }
                top.RequestAnimationFrame(next => Frame(top, generation, next));
            }

            private void Stop()
            {
                _running = false;
                _generation++;
                _speed = 0;
            }
        }
    }
}
