// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Sillet.Mobile.UI
{
    public sealed class PageDeck : Control
    {
        private readonly List<Control> _pages = new List<Control>();
        private readonly HashSet<Control> _sticky = new HashSet<Control>();
        private Control _active;
        private Control _warming;

        public Control Active => _active;

        public bool Holds(Control page)
        {
            return page != null && _pages.Contains(page);
        }

        public bool IsReady(Control page)
        {
            return page != null && _sticky.Contains(page) && VisualChildren.Contains(page);
        }

        public void Add(Control page, bool sticky = false)
        {
            if (page == null) return;
            if (sticky) _sticky.Add(page);
            if (_pages.Contains(page)) return;
            _pages.Add(page);
            LogicalChildren.Add(page);
        }

        public void Show(Control page)
        {
            if (ReferenceEquals(_active, page)) return;
            if (page != null) Add(page);
            var old = _active;
            _active = page;
            if (page != null)
            {
                if (ReferenceEquals(page, _warming)) _warming = null;
                page.Opacity = 1;
                page.IsHitTestVisible = true;
                page.IsVisible = true;
                if (!VisualChildren.Contains(page)) VisualChildren.Add(page);
            }
            if (old != null && !ReferenceEquals(old, _warming)) Park(old);
            InvalidateMeasure();
        }

        public void Warm(Control page)
        {
            if (page == null || ReferenceEquals(page, _active) || ReferenceEquals(page, _warming)) return;
            Add(page);
            EndWarm();
            _warming = page;
            page.Opacity = 0;
            page.IsHitTestVisible = false;
            page.IsVisible = true;
            if (!VisualChildren.Contains(page)) VisualChildren.Insert(0, page);
            InvalidateMeasure();
        }

        public void EndWarm()
        {
            var page = _warming;
            if (page == null) return;
            _warming = null;
            if (!ReferenceEquals(page, _active)) Park(page);
            page.Opacity = 1;
            page.IsHitTestVisible = true;
            InvalidateMeasure();
        }

        public void Clear()
        {
            _active = null;
            _warming = null;
            VisualChildren.Clear();
            foreach (var page in _pages) LogicalChildren.Remove(page);
            _pages.Clear();
            _sticky.Clear();
            InvalidateMeasure();
        }

        private void Park(Control page)
        {
            if (_sticky.Contains(page)) page.IsVisible = false;
            else VisualChildren.Remove(page);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            double width = 0, height = 0;
            foreach (var visual in VisualChildren)
            {
                var child = visual as Layoutable;
                if (child == null || !child.IsVisible) continue;
                child.Measure(availableSize);
                width = Math.Max(width, child.DesiredSize.Width);
                height = Math.Max(height, child.DesiredSize.Height);
            }
            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var rect = new Rect(finalSize);
            foreach (var visual in VisualChildren)
            {
                var child = visual as Layoutable;
                if (child != null && child.IsVisible) child.Arrange(rect);
            }
            return finalSize;
        }

        public override void Render(DrawingContext context)
        {
            context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        }
    }
}
