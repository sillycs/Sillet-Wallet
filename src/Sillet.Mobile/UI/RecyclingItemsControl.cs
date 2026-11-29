// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;

namespace Sillet.Mobile.UI
{
    public class RecyclingItemsControl : ItemsControl
    {
        protected override Type StyleKeyOverride => typeof(ItemsControl);

        protected override void PrepareContainerForItemOverride(Control container, object item, int index)
        {
            var template = ItemTemplate;
            if (container is ContentPresenter presenter && template != null && !ReferenceEquals(container, item))
            {
                if (!ReferenceEquals(presenter.ContentTemplate, template))
                    presenter.SetCurrentValue(ContentPresenter.ContentTemplateProperty, template);
                if (!ReferenceEquals(presenter.Content, item))
                    presenter.SetCurrentValue(ContentPresenter.ContentProperty, item);
                return;
            }
            base.PrepareContainerForItemOverride(container, item, index);
        }

        protected override void ClearContainerForItemOverride(Control container)
        {
            if (container is ContentPresenter && ItemTemplate != null) return;
            base.ClearContainerForItemOverride(container);
        }
    }
}
