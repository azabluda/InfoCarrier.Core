// Licensed under the MIT license. See license.txt file in the project root for license information.

using System.Globalization;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Northwind.Shared;
using Northwind.Shared.Model;

namespace Northwind.Maui;

internal sealed class OrdersPane : SamplePane
{
    private sealed record OrderRow(int Id, string Company, DateTime Placed);

    private readonly IDbContextFactory<NorthwindContext> _contexts;
    private readonly PagedTable _table;
    private readonly VerticalStackLayout _detail = new() { Spacing = 10 };
    private readonly HashSet<OrderDetail> _invalid = [];
    private NorthwindContext? _context;
    private Order? _order;
    private Button? _save;
    private bool _wide;

    internal OrdersPane(IDbContextFactory<NorthwindContext> contexts)
        : base(NorthwindUi.OrdersTitle, "Select a row to open its order. Load related data on demand and save several edits together.")
    {
        _contexts = contexts;
        _table = new PagedTable(["Order", "Customer", "Placed"], [1, 2.4, 1.65], SelectAsync);
        _table.Changed += page => RunAsync(token => LoadPageAsync(page, token), showBusy: false);

        Border detail = NorthwindUi.Card(_detail, 14);
        var columns = new Grid
        {
            RowSpacing = 14,
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(0) },
        };
        columns.Add(_table, 0, 0);
        columns.Add(detail, 0, 1);
        columns.SizeChanged += (_, _) =>
        {
            bool wide = columns.Width >= 860;
            if (wide == _wide)
            {
                return;
            }

            _wide = wide;
            columns.ColumnDefinitions[1].Width = wide ? new GridLength(.9, GridUnitType.Star) : new GridLength(0);
            columns.ColumnSpacing = wide ? 14 : 0;
            Grid.SetColumn(detail, wide ? 1 : 0);
            Grid.SetRow(detail, wide ? 0 : 1);
        };
        Body.Add(columns);
    }

    internal override Task OpenAsync() => RunAsync(async token =>
    {
        await LoadPageAsync(_table.Page, token);
        await LoadOrderAsync(1, token);
    });

    protected override ValueTask ReleaseAsync() => _context?.DisposeAsync() ?? ValueTask.CompletedTask;

    private async Task LoadPageAsync(TablePage page, CancellationToken token)
    {
        await using NorthwindContext context = await _contexts.CreateDbContextAsync(token);
        int total = await context.Orders.CountAsync(token);
        List<OrderRow> rows = await Sort(context.Orders, page)
            .Skip(page.Index * PagedTable.PageSize).Take(PagedTable.PageSize)
            .Select(order => new OrderRow(order.Id, order.Customer!.CompanyName, order.OrderDate))
            .ToListAsync(token);
        _table.Draw(rows.ConvertAll(row => new TableRow([$"{row.Id}", row.Company, row.Placed.ToString("yyyy-MM-dd")], row.Id)), total, page);
    }

    private static IOrderedQueryable<Order> Sort(IQueryable<Order> query, TablePage page) => page.SortColumn switch
    {
        1 => Ordered(query, order => order.Customer!.CompanyName, page.Ascending).ThenBy(order => order.Id),
        2 => Ordered(query, order => order.OrderDate, page.Ascending).ThenBy(order => order.Id),
        _ => Ordered(query, order => order.Id, page.Ascending),
    };

    private static IOrderedQueryable<Order> Ordered<TKey>(IQueryable<Order> query, Expression<Func<Order, TKey>> key, bool ascending) =>
        ascending ? query.OrderBy(key) : query.OrderByDescending(key);

    private Task SelectAsync(int orderId) => RunAsync(token => LoadOrderAsync(orderId, token));

    private async Task LoadOrderAsync(int orderId, CancellationToken token)
    {
        await ReleaseAsync();
        _context = null;
        _order = null;
        _save = null;
        _invalid.Clear();
        _detail.Clear();

        _context = await _contexts.CreateDbContextAsync(token);
        _order = await _context.Orders.SingleOrDefaultAsync(order => order.Id == orderId, token);
        _table.SelectOrder(_order?.Id);
        if (_order is null)
        {
            _detail.Add(NorthwindUi.Text($"Order {orderId} was unavailable."));
            return;
        }

        _detail.Add(NorthwindUi.Text($"Order {_order.Id}", 20, bold: true));
        _detail.Add(NorthwindUi.Text($"Placed {_order.OrderDate:yyyy-MM-dd} · Customer {_order.CustomerId}"));
        Button customer = NorthwindUi.Action("Load customer");
        customer.Clicked += async (_, _) => await RunAsync(async loadToken =>
        {
            await _context.Entry(_order).Reference(order => order.Customer).LoadAsync(loadToken);
            string name = _order.Customer is { } value ? $"{value.CompanyName} · {value.City}" : "Customer unavailable";
            _detail.Insert(_detail.Children.IndexOf(customer), NorthwindUi.Text(name));
            _detail.Remove(customer);
        });
        Button lines = NorthwindUi.Action("Load lines");
        lines.Clicked += async (_, _) => await RunAsync(async loadToken =>
        {
            await _context.Entry(_order).Collection(order => order.OrderDetails).LoadAsync(loadToken);
            _detail.Remove(lines);
            DrawLines(_order.OrderDetails);
        });
        _detail.Add(customer);
        _detail.Add(lines);
    }

    private void DrawLines(IReadOnlyCollection<OrderDetail> lines)
    {
        _detail.Add(NorthwindUi.Text("Line quantities", 16, bold: true));
        if (lines.Count == 0)
        {
            _detail.Add(NorthwindUi.Text("This order has no lines."));
            return;
        }

        foreach (OrderDetail line in lines.OrderBy(line => line.ProductId))
        {
            var row = new Grid
            {
                ColumnSpacing = 8,
                ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(145) },
            };
            row.Add(NorthwindUi.Text($"Product {line.ProductId} · {line.UnitPrice:N2}"), 0, 0);
            var quantity = new QuantityInput(line.Quantity)
            {
                AutomationId = $"Quantity{line.ProductId}",
            };
            SemanticProperties.SetDescription(quantity, $"Quantity for product {line.ProductId}");
            quantity.TextEdited += text => QuantityChanged(line, text);
            row.Add(quantity, 1, 0);
            _detail.Add(row);
        }

        _save = NorthwindUi.Action("");
        _save.AutomationId = "SaveOrder";
        _save.Clicked += async (_, _) => await RunAsync(async token =>
        {
            int saved = await _context!.SaveChangesAsync(token);
            UpdateSave();
            ShowStatus($"Saved {saved} entries in one SaveChanges request.");
        });
        _detail.Add(_save);
        UpdateSave();
    }

    private void QuantityChanged(OrderDetail line, string text)
    {
        if (int.TryParse(text, NumberStyles.None, CultureInfo.CurrentCulture, out int quantity))
        {
            var property = _context!.Entry(line).Property(detail => detail.Quantity);
            property.CurrentValue = quantity;
            property.IsModified = quantity != property.OriginalValue;
            _invalid.Remove(line);
        }
        else
        {
            _invalid.Add(line);
        }

        UpdateSave();
        ShowStatus(_invalid.Count == 0 ? "" : "Enter a whole number from zero for each quantity.");
    }

    private void UpdateSave()
    {
        int changes = _context!.ChangeTracker.Entries().Count(entry => entry.State == EntityState.Modified);
        if (_save is null)
        {
            return;
        }

        _save.IsEnabled = changes > 0 && _invalid.Count == 0;
        _save.Text = $"Save {changes} change{(changes == 1 ? "" : "s")}";
    }
}
