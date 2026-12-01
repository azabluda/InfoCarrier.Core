// Licensed under the MIT license. See license.txt file in the project root for license information.

using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Northwind.Shared;
using Northwind.Shared.Model;

namespace Northwind.Maui.Orders;

[WinRT.GeneratedBindableCustomProperty]
internal sealed partial record OrderRow(int Id, string Company, DateTime Placed)
{
    public string PlacedDate => Placed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public int ServerSortKey => 0;
}

internal sealed class OrderLine : ObservableObject
{
    private double? _value;

    internal OrderLine(OrderDetail detail)
    {
        Detail = detail;
        _value = detail.Quantity;
    }

    internal OrderDetail Detail { get; }
    internal int? Quantity => Value is double value && value >= 0 && value <= int.MaxValue && value == Math.Truncate(value)
        ? (int)value
        : null;
    public int ProductId => Detail.ProductId;
    public string Product => $"Product {Detail.ProductId} · {Detail.UnitPrice:N2}";
    public double? Value { get => _value; set => SetProperty(ref _value, value); }
}

internal sealed partial class OrdersViewModel(IDbContextFactory<NorthwindContext> contexts) : PagedViewModel<OrderRow>(contexts)
{
    private NorthwindContext? _context;
    private Order? _order;
    private int _pending;

    public int? OrderId => _order?.Id;
    public string Heading => _order is null ? "Choose an order" : $"Order {_order.Id}";
    public string? Summary => _order is null ? null : $"Placed {_order.OrderDate:yyyy-MM-dd} · Customer {_order.CustomerId}";
    public string? Customer { get; private set; }
    public IReadOnlyList<OrderLine>? Lines { get; private set; }
    public bool HasInvalidQuantities => Lines?.Any(line => line.Quantity is null) ?? false;

    public bool ShowLoadCustomer => OrderId is not null && Customer is null;
    public bool ShowLoadLines => OrderId is not null && Lines is null;
    public bool HasLoadedLines => Lines is not null;
    public bool HasNoLines => Lines is { Count: 0 };
    public bool ShowSave => Lines is { Count: > 0 };
    public bool CanEditQuantities => !Busy;
    public string SaveText => $"Save {_pending} {(_pending == 1 ? "change" : "changes")}";

    private bool CanLoadCustomer => !Busy && _context is not null && ShowLoadCustomer;
    private bool CanLoadLines => !Busy && _context is not null && ShowLoadLines;
    private bool CanSave => !Busy && _context is not null && _pending > 0 && !HasInvalidQuantities;

    public override Task OpenAsync() => RunAsync(async token =>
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
        OnPropertyChanged(nameof(OrderId));
        OnPropertyChanged(nameof(Heading));
        OnPropertyChanged(nameof(Summary));
        RefreshCustomer();
        RefreshLines();
    }

    [RelayCommand(CanExecute = nameof(CanLoadCustomer))]
    private Task LoadCustomerAsync() => CanLoadCustomer ? RunAsync(async token =>
    {
        await _context!.Entry(_order!).Reference(order => order.Customer).LoadAsync(token);
        Customer = _order!.Customer is { } customer ? $"{customer.CompanyName} · {customer.City}" : "Customer unavailable";
        RefreshCustomer();
    }) : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanLoadLines))]
    private Task LoadLinesAsync() => CanLoadLines ? RunAsync(async token =>
    {
        await _context!.Entry(_order!).Collection(order => order.OrderDetails).LoadAsync(token);
        Lines = _order!.OrderDetails.OrderBy(line => line.ProductId).Select(detail => new OrderLine(detail)).ToArray();
        foreach (OrderLine line in Lines)
        {
            line.PropertyChanged += OnLineChanged;
        }

        RefreshLines();
    }) : Task.CompletedTask;

    private void OnLineChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(OrderLine.Value) && sender is OrderLine line)
        {
            if (line.Quantity is int quantity)
            {
                var property = _context!.Entry(line.Detail).Property(detail => detail.Quantity);
                property.CurrentValue = quantity;
                property.IsModified = quantity != property.OriginalValue;
            }

            RefreshQuantities();
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task SaveAsync() => CanSave ? RunAsync(async token =>
    {
        int count = await _context!.SaveChangesAsync(token);
        Status = $"Saved {count} {(count == 1 ? "entry" : "entries")} in one SaveChanges request.";
        RefreshQuantities();
    }) : Task.CompletedTask;

    protected override void OnBusyChanged()
    {
        base.OnBusyChanged();
        OnPropertyChanged(nameof(CanEditQuantities));
        LoadCustomerCommand.NotifyCanExecuteChanged();
        LoadLinesCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
    }

    private void RefreshCustomer()
    {
        OnPropertyChanged(nameof(Customer));
        OnPropertyChanged(nameof(ShowLoadCustomer));
        LoadCustomerCommand.NotifyCanExecuteChanged();
    }

    private void RefreshLines()
    {
        OnPropertyChanged(nameof(Lines));
        OnPropertyChanged(nameof(ShowLoadLines));
        OnPropertyChanged(nameof(HasLoadedLines));
        OnPropertyChanged(nameof(HasNoLines));
        OnPropertyChanged(nameof(ShowSave));
        LoadLinesCommand.NotifyCanExecuteChanged();
        RefreshQuantities();
    }

    private void RefreshQuantities()
    {
        _pending = _context?.ChangeTracker.Entries<OrderDetail>().Count(line => line.State == EntityState.Modified) ?? 0;
        OnPropertyChanged(nameof(SaveText));
        OnPropertyChanged(nameof(HasInvalidQuantities));
        SaveCommand.NotifyCanExecuteChanged();
    }

    protected override ValueTask ReleaseAsync()
    {
        if (Lines is { } lines)
        {
            foreach (OrderLine line in lines)
            {
                line.PropertyChanged -= OnLineChanged;
            }
        }

        NorthwindContext? context = _context;
        _context = null;
        return context?.DisposeAsync() ?? ValueTask.CompletedTask;
    }
}
