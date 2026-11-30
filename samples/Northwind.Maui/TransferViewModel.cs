// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Northwind.Shared;
using Northwind.Shared.Model;

namespace Northwind.Maui;

internal sealed record CustomerOption(string Id, string Company);

internal sealed class TransferViewModel(IDbContextFactory<NorthwindContext> contexts) : SampleViewModel(contexts)
{
    public IReadOnlyList<CustomerOption> Customers { get; private set; } = [];
    public string? CustomerId { get; private set; }
    public int? Stock { get; private set; }

    public Task OpenAsync() => RunAsync(async token =>
    {
        await using NorthwindContext context = await Contexts.CreateDbContextAsync(token);
        Customers = await context.Customers.OrderBy(c => c.CompanyName)
            .Select(c => new CustomerOption(c.Id, c.CompanyName)).ToListAsync(token);
        Notify(nameof(Customers));
        await ReadBackAsync(token);
    });

    public Task TransferAsync(CustomerOption target, bool forceFailure) => RunAsync(async token =>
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
        Notify(nameof(CustomerId));
        Notify(nameof(Stock));
    }
}
