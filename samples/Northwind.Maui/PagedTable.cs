// Licensed under the MIT license. See license.txt file in the project root for license information.

namespace Northwind.Maui;

internal sealed record TableRow(string[] Cells, int? OrderId = null);

internal readonly record struct TablePage(int Index, int SortColumn, bool Ascending);

internal sealed class PagedTable : ContentView
{
    internal const int PageSize = 12;

    private readonly string[] _columns;
    private readonly double[] _weights;
    private readonly Button[] _headers;
    private readonly Button _previous = NorthwindUi.Action("Previous");
    private readonly Button _next = NorthwindUi.Action("Next");
    private readonly Label _page = NorthwindUi.Text(size: 12, muted: true);
    private readonly Label _empty = NorthwindUi.Text("No rows to display.", muted: true);
    private readonly ActivityIndicator _loading = new() { WidthRequest = 18, HeightRequest = 18 };
    private readonly Func<int, Task>? _openOrder;
    private readonly (View Container, Label[] Cells, Button? Select)[] _slots = new (View, Label[], Button?)[PageSize];
    private IReadOnlyList<TableRow> _rows = [];
    private int? _selectedOrder;
    private bool _requesting;

    internal PagedTable(string[] columns, double[] weights, Func<int, Task>? openOrder = null)
    {
        _columns = columns;
        _weights = weights;
        _openOrder = openOrder;
        _headers = new Button[columns.Length];

        Grid header = Row();
        for (int i = 0; i < columns.Length; i++)
        {
            int column = i;
            Button button = NorthwindUi.Action(columns[i]);
            button.HorizontalOptions = LayoutOptions.Fill;
            button.Padding = new Thickness(4, 6);
            button.BorderWidth = 0;
            button.Clicked += async (_, _) => await SortAsync(column);
            _headers[i] = button;
            header.Add(button, i, 0);
        }

        _previous.Clicked += async (_, _) => await MoveAsync(-1);
        _next.Clicked += async (_, _) => await MoveAsync(1);
        _previous.IsEnabled = _next.IsEnabled = false;
        var pageStatus = new HorizontalStackLayout { Spacing = 8, Children = { _page, _loading } };
        var pageButtons = new HorizontalStackLayout { Spacing = 8, Children = { _previous, _next } };
        var pager = new FlexLayout
        {
            Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
            AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center,
            JustifyContent = Microsoft.Maui.Layouts.FlexJustify.SpaceBetween,
            Padding = new Thickness(12, 8),
            Children = { pageStatus, pageButtons },
        };
        var body = new VerticalStackLayout { Children = { header } };
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i] = CreateSlot(i);
            body.Add(_slots[i].Container);
        }

        _empty.Margin = new Thickness(12, 14);
        body.Add(_empty);
        body.Add(pager);
        Content = NorthwindUi.Card(body);
        UpdateHeaders();
    }

    internal event Func<TablePage, Task>? Changed;

    internal TablePage Page { get; private set; } = new(0, 0, true);

    internal void Draw(IReadOnlyList<TableRow> rows, int total, TablePage page)
    {
        Page = page;
        _rows = rows;
        for (int i = 0; i < _slots.Length; i++)
        {
            (View container, Label[] cells, Button? select) = _slots[i];
            if (i < rows.Count)
            {
                for (int column = 0; column < cells.Length; column++)
                {
                    cells[column].Text = rows[i].Cells[column];
                }

                if (select is not null)
                {
                    SemanticProperties.SetDescription(select, $"Order {rows[i].OrderId}, {rows[i].Cells[1]}, {rows[i].Cells[2]}");
                }
            }

            container.IsVisible = i < rows.Count;
        }

        _empty.Text = "No matching rows.";
        _empty.IsVisible = rows.Count == 0;
        SelectOrder(_selectedOrder);
        UpdateHeaders();
        int pages = Math.Max(1, (total + PageSize - 1) / PageSize);
        _page.Text = $"{total:N0} {(total == 1 ? "row" : "rows")} · Page {Page.Index + 1} of {pages}";
        _previous.IsEnabled = Page.Index > 0;
        _next.IsEnabled = Page.Index < pages - 1;
    }

    internal void SelectOrder(int? selected)
    {
        _selectedOrder = selected;
        if (_openOrder is null)
        {
            return;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            NorthwindUi.ShadeRow(_slots[i].Container, i % 2 == 1, _rows[i].OrderId == selected);
        }
    }

    private (View Container, Label[] Cells, Button? Select) CreateSlot(int index)
    {
        Grid grid = Row();
        var cells = new Label[_columns.Length];
        for (int column = 0; column < cells.Length; column++)
        {
            var label = NorthwindUi.Text();
            label.LineBreakMode = LineBreakMode.TailTruncation;
            cells[column] = label;
            grid.Add(label, column, 0);
        }

        var container = new Grid
        {
            IsVisible = false,
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
        };
        container.Add(NorthwindUi.Divider(), 0, 0);
        container.Add(grid, 0, 1);
        NorthwindUi.ShadeRow(container, index % 2 == 1);
        if (_openOrder is not { } openOrder)
        {
            return (container, cells, null);
        }

        var select = new Button
        {
            AutomationId = $"OrderRow{index + 1}",
            BackgroundColor = Colors.Transparent,
            BorderWidth = 0,
            Padding = 0,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill,
        };
        select.Clicked += async (_, _) =>
        {
            if (!_requesting && index < _rows.Count && _rows[index].OrderId is int orderId)
            {
                await openOrder(orderId);
            }
        };
        Grid.SetRowSpan(select, 2);
        container.Add(select, 0, 0);
        return (container, cells, select);
    }

    private Grid Row()
    {
        var grid = new Grid { Padding = new Thickness(10, 4), ColumnSpacing = 8, MinimumHeightRequest = 34 };
        foreach (double weight in _weights)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(weight, GridUnitType.Star)));
        }

        return grid;
    }

    private Task SortAsync(int column) =>
        RequestAsync(new TablePage(0, column, Page.SortColumn != column || !Page.Ascending));

    private Task MoveAsync(int step) => RequestAsync(Page with { Index = Page.Index + step });

    private async Task RequestAsync(TablePage page)
    {
        if (_requesting || Changed is not { } changed)
        {
            return;
        }

        _requesting = true;
        _loading.IsRunning = true;
        try
        {
            await changed(page);
        }
        finally
        {
            _loading.IsRunning = false;
            _requesting = false;
        }
    }

    private void UpdateHeaders()
    {
        for (int i = 0; i < _headers.Length; i++)
        {
            _headers[i].Text = i == Page.SortColumn ? $"{_columns[i]} {(Page.Ascending ? "↑" : "↓")}" : _columns[i];
        }
    }
}
