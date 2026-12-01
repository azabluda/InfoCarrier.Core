// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.Maui.Layouts;

namespace Northwind.Maui;

internal static class SampleViews
{
    internal static Label Title(string text, double size = 22) => new()
    {
        Text = text, FontSize = size, FontAttributes = FontAttributes.Bold,
        VerticalTextAlignment = TextAlignment.Center,
    };

    internal static Button Action(string text, string? id = null) => new()
    {
        Text = text, AutomationId = id, HorizontalOptions = LayoutOptions.Start,
    };

    internal static Grid Pane(string title, string description, object model, View content)
    {
        var heading = Title(title);
        SemanticProperties.SetHeadingLevel(heading, SemanticHeadingLevel.Level1);
        var status = new Label { LineBreakMode = LineBreakMode.TailTruncation };
        status.SetBinding(Label.TextProperty, nameof(SampleViewModel.Status));
        var progress = new ActivityIndicator { WidthRequest = 18, HeightRequest = 18, HorizontalOptions = LayoutOptions.Start };
        progress.SetBinding(ActivityIndicator.IsRunningProperty, nameof(SampleViewModel.Busy));
        var footer = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(18), new(GridLength.Star) } };
        footer.Add(progress);
        footer.Add(status, 1);
        var pane = new Grid
        {
            BindingContext = model,
            Padding = 16,
            RowSpacing = 10,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(24) },
        };
        pane.Add(heading);
        pane.Add(new Label { Text = description }, 0, 1);
        pane.Add(content, 0, 2);
        pane.Add(footer, 0, 3);
        return pane;
    }

    internal static FlexLayout Pager<T>(PagedViewModel<T> model)
    {
        Button first = Action("First");
        Button previous = Action("Previous");
        Button next = Action("Next");
        Button last = Action("Last");
        first.Clicked += async (_, _) => await model.FirstAsync();
        previous.Clicked += async (_, _) => await model.PreviousAsync();
        next.Clicked += async (_, _) => await model.NextAsync();
        last.Clicked += async (_, _) => await model.LastAsync();
        var page = new Label { VerticalTextAlignment = TextAlignment.Center };
        page.SetBinding(Label.TextProperty, nameof(model.PageText));
        var paging = new FlexLayout
        {
            Wrap = FlexWrap.Wrap, AlignItems = FlexAlignItems.Center,
            Children = { first, previous, page, next, last },
        };
        foreach (View item in paging.Children.Cast<View>())
        {
            item.Margin = new Thickness(0, 2, 6, 2);
        }

        void UpdateControls()
        {
            first.IsEnabled = previous.IsEnabled = !model.Busy && model.HasPrevious;
            next.IsEnabled = last.IsEnabled = !model.Busy && model.HasNext;
        }

        model.PropertyChanged += (_, _) => UpdateControls();
        UpdateControls();
        return paging;
    }
}
