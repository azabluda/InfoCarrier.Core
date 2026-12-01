// Licensed under the MIT license. See license.txt file in the project root for license information.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Northwind.Shared;
using Northwind.Shared.Model;

namespace Northwind.Maui.Transfer;

internal sealed record CustomerOption(string Id, string Company);

internal sealed partial class TransferViewModel(IDbContextFactory<NorthwindContext> contexts) : SampleViewModel(contexts)
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TransferCommand))]
    public partial CustomerOption? SelectedCustomer { get; set; }

    [ObservableProperty]
    public partial bool ForceFailure { get; set; }

    public IList<CustomerOption> Customers { get; private set; } = [];
    public string? CustomerId { get; private set; }
    public int? Stock { get; private set; }

    public override Task OpenAsync() => RunAsync(async token =>
    {
        await using NorthwindContext context = await Contexts.CreateDbContextAsync(token);
        Customers = await context.Customers.OrderBy(c => c.CompanyName)
            .Select(c => new CustomerOption(c.Id, c.CompanyName)).ToListAsync(token);
        OnPropertyChanged(nameof(Customers));
        SelectedCustomer = Customers.FirstOrDefault(customer => customer.Id == "ANATR");
        await ReadBackAsync(token);
    });

    private bool CanTransfer => !Busy && SelectedCustomer is not null;
    public bool CanEditTransfer => !Busy;

    protected override void OnBusyChanged()
    {
        OnPropertyChanged(nameof(CanEditTransfer));
        TransferCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanTransfer))]
    private Task TransferAsync() => SelectedCustomer is { } target && !Busy
        ? TransferAsync(target, ForceFailure)
        : Task.CompletedTask;

    private Task TransferAsync(CustomerOption target, bool forceFailure) => RunAsync(async token =>
    {
        try
        {
            await using NorthwindContext context = await Contexts.CreateDbContextAsync(token);
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(token);
            try
            {
                Order order = await context.Orders.SingleAsync(o => o.Id == 1, token);
                Product product = await context.Products.SingleAsync(p => p.Id == 1, token);
                order.CustomerId = target.Id;
                product.UnitsInStock--;
                await context.SaveChangesAsync(token);
                if (forceFailure)
                {
                    order.CustomerId = "ZZZZZ";
                    await context.SaveChangesAsync(token);
                }

                await transaction.CommitAsync(token);
                Status = $"Committed. Order 1 belongs to {target.Company}, and stock fell by one.";
            }
            catch (Exception exception) when (!token.IsCancellationRequested)
            {
                await transaction.RollbackAsync(token);
                Status = $"Rolled back. {exception.GetBaseException().Message}";
            }
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                await ReadBackAsync(token);
            }
        }
    });

    private async Task ReadBackAsync(CancellationToken token)
    {
        await using NorthwindContext context = await Contexts.CreateDbContextAsync(token);
        CustomerId = await context.Orders.Where(o => o.Id == 1).Select(o => o.CustomerId).SingleAsync(token);
        Stock = await context.Products.Where(p => p.Id == 1).Select(p => p.UnitsInStock).SingleAsync(token);
        OnPropertyChanged(nameof(CustomerId));
        OnPropertyChanged(nameof(Stock));
    }
}
