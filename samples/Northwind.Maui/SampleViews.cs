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

    internal static Grid TableRow(double[] widths, string[]? headings, params BindingBase[] cells)
    {
        var row = new Grid { ColumnSpacing = 8, Padding = new Thickness(8, 6), MinimumHeightRequest = 28 };
        for (int i = 0; i < widths.Length; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(widths[i], GridUnitType.Star)));
            var cell = new Label { LineBreakMode = LineBreakMode.TailTruncation, VerticalTextAlignment = TextAlignment.Center };
            if (headings is not null)
            {
                cell.Text = headings[i];
                cell.FontAttributes = FontAttributes.Bold;
            }
            else
            {
                cell.SetBinding(Label.TextProperty, cells[i]);
            }

            row.Add(cell, i);
        }

        return row;
    }

    internal static Grid PagedList<T>(PagedViewModel<T> model, CollectionView list, string[] columns, double[] widths)
    {
        var sort = new Picker { Title = "Sort by", ItemsSource = columns, SelectedIndex = 0, AutomationId = "SortColumn" };
        var direction = new Picker { Title = "Sort direction", ItemsSource = new[] { "Ascending", "Descending" }, SelectedIndex = 0, AutomationId = "SortDirection" };
        SemanticProperties.SetDescription(sort, "Sort by column");
        SemanticProperties.SetDescription(direction, "Sort direction");
        bool restoringSort = false;
        async void SortChanged(object? sender, EventArgs args)
        {
            if (restoringSort || sort.SelectedIndex < 0 || direction.SelectedIndex < 0)
            {
                return;
            }

            await model.SortAsync(sort.SelectedIndex, direction.SelectedIndex == 1);
            restoringSort = true;
            sort.SelectedIndex = model.SortColumn;
            direction.SelectedIndex = model.Descending ? 1 : 0;
            restoringSort = false;
        }

        sort.SelectedIndexChanged += SortChanged;
        direction.SelectedIndexChanged += SortChanged;
        var sorting = new HorizontalStackLayout { Spacing = 8, Children = { sort, direction } };
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(model.Busy))
            {
                sorting.IsEnabled = !model.Busy;
            }
        };
        list.EmptyView = new Label { Text = "No rows to display.", Margin = 8 };
        list.SetBinding(ItemsView.ItemsSourceProperty, nameof(model.Rows));
        var layout = new Grid
        {
            RowSpacing = 4,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
        };
        layout.Add(sorting);
        layout.Add(TableRow(widths, columns), 0, 1);
        layout.Add(list, 0, 2);
        layout.Add(Pager(model), 0, 3);
        return layout;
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
