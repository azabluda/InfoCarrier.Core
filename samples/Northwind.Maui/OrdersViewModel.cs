// Licensed under the MIT license. See license.txt file in the project root for license information.

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Northwind.Shared;
using Northwind.Shared.Model;

namespace Northwind.Maui;

internal sealed record OrderRow(int Id, string Company, DateTime Placed)
{
    public override string ToString() => $"Order {Id}, {Company}, {Placed:yyyy-MM-dd}";
}

internal sealed class OrderLine : ViewModel
{
    private string _text;
    private int _stepValue;

    internal OrderLine(OrderDetail detail)
    {
        Detail = detail;
        _stepValue = detail.Quantity;
        _text = detail.Quantity.ToString(CultureInfo.CurrentCulture);
    }

    internal OrderDetail Detail { get; }
    internal int? Quantity => int.TryParse(Text, NumberStyles.None, CultureInfo.CurrentCulture, out int quantity) ? quantity : null;
    public string Product => $"Product {Detail.ProductId} · {Detail.UnitPrice:N2}";
    public string Text
    {
        get => _text;
        set
        {
            if (Set(ref _text, value) && Quantity is int quantity && quantity != _stepValue)
            {
                _stepValue = quantity;
                Notify(nameof(StepValue));
            }
        }
    }

    public double StepValue
    {
        get => _stepValue;
        set
        {
            if ((int)value != _stepValue)
            {
                Text = ((int)value).ToString(CultureInfo.CurrentCulture);
            }
        }
    }
}

internal sealed class OrdersViewModel(IDbContextFactory<NorthwindContext> contexts) : PagedViewModel<OrderRow>(contexts)
{
    private NorthwindContext? _context;
    private Order? _order;

    public int? OrderId => _order?.Id;
    public string Heading => _order is null ? "Choose an order" : $"Order {_order.Id}";
    public string? Summary => _order is null ? null : $"Placed {_order.OrderDate:yyyy-MM-dd} · Customer {_order.CustomerId}";
    public string? Customer { get; private set; }
    public IReadOnlyList<OrderLine>? Lines { get; private set; }
    public int Pending => _context?.ChangeTracker.Entries<OrderDetail>().Count(line => line.State == EntityState.Modified) ?? 0;
    public bool HasInvalidQuantities => Lines?.Any(line => line.Quantity is null) ?? false;

    public Task OpenAsync() => RunAsync(async token =>
    {
        await LoadAsync(0, 0, false, token);
        await LoadOrderAsync(1, token);
    });

    public Task SelectAsync(int orderId) => orderId == OrderId ? Task.CompletedTask : RunAsync(token => LoadOrderAsync(orderId, token));

    protected override async Task LoadAsync(int page, int sort, bool descending, CancellationToken token)
    {
        await using NorthwindContext context = await Contexts.CreateDbContextAsync(token);
        int total = await context.Orders.CountAsync(token);
        IOrderedQueryable<Order> ordered = sort switch
        {
            1 => Ordered(context.Orders, o => o.Customer!.CompanyName, descending).ThenBy(o => o.Id),
            2 => Ordered(context.Orders, o => o.OrderDate, descending).ThenBy(o => o.Id),
            _ => Ordered(context.Orders, o => o.Id, descending),
        };
        List<OrderRow> rows = await ordered.Skip(page * PageSize).Take(PageSize)
            .Select(o => new OrderRow(o.Id, o.Customer!.CompanyName, o.OrderDate)).ToListAsync(token);
        UpdatePage(rows, total, page, sort, descending);
    }

    private async Task LoadOrderAsync(int orderId, CancellationToken token)
    {
        NorthwindContext next = await Contexts.CreateDbContextAsync(token);
        Order? order;
        try
        {
            order = await next.Orders.SingleOrDefaultAsync(o => o.Id == orderId, token);
        }
        catch
        {
            await next.DisposeAsync();
            throw;
        }

        await ReleaseAsync();
        _context = next;
        _order = order;
        Customer = null;
        Lines = null;
        Notify(nameof(OrderId));
        Notify(nameof(Heading));
        Notify(nameof(Summary));
        Notify(nameof(Customer));
        Notify(nameof(Lines));
    }

    public Task LoadCustomerAsync() => RunAsync(async token =>
    {
        await _context!.Entry(_order!).Reference(order => order.Customer).LoadAsync(token);
        Customer = _order!.Customer is { } customer ? $"{customer.CompanyName} · {customer.City}" : "Customer unavailable";
        Notify(nameof(Customer));
    });

    public Task LoadLinesAsync() => RunAsync(async token =>
    {
        await _context!.Entry(_order!).Collection(order => order.OrderDetails).LoadAsync(token);
        Lines = _order!.OrderDetails.OrderBy(line => line.ProductId).Select(detail => new OrderLine(detail)).ToArray();
        foreach (OrderLine line in Lines)
        {
            line.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(OrderLine.Text))
                {
                    if (line.Quantity is int quantity)
                    {
                        var property = _context.Entry(line.Detail).Property(detail => detail.Quantity);
                        property.CurrentValue = quantity;
                        property.IsModified = quantity != property.OriginalValue;
                    }

                    Notify(nameof(Pending));
                    Notify(nameof(HasInvalidQuantities));
                }
            };
        }

        Notify(nameof(Lines));
    });

    public Task SaveAsync() => RunAsync(async token =>
    {
        if (Pending == 0 || HasInvalidQuantities || Lines is null)
        {
            return;
        }

        int count = await _context!.SaveChangesAsync(token);
        Status = $"Saved {count} {(count == 1 ? "entry" : "entries")} in one SaveChanges request.";
        Notify(nameof(Pending));
    });

    protected override ValueTask ReleaseAsync() => _context?.DisposeAsync() ?? ValueTask.CompletedTask;
}
