// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Northwind.Shared;
using Northwind.Shared.Model;

namespace Northwind.Maui;

internal sealed class TransferPane : SamplePane
{
    private sealed record CustomerOption(string Id, string Company);

    private readonly IDbContextFactory<NorthwindContext> _contexts;
    private readonly Picker _customer = new() { Title = "Choose a customer", AutomationId = "TransferCustomer" };
    private readonly CheckBox _forceFailure = new() { AutomationId = "ForceTransferFailure" };
    private readonly Label _customerValue = NorthwindUi.Text("…", bold: true);
    private readonly Label _stock = NorthwindUi.Text("…", bold: true);
    private List<CustomerOption> _customers = [];

    internal TransferPane(IDbContextFactory<NorthwindContext> contexts)
        : base(NorthwindUi.TransferTitle, "Move order 1 to another customer and reduce stock in one transaction.")
    {
        _contexts = contexts;
        SemanticProperties.SetDescription(_forceFailure, "Force a failure part-way");
        Button transfer = NorthwindUi.Action("Transfer order", primary: true);
        transfer.Clicked += async (_, _) => await RunAsync(TransferAsync);
        var options = new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                NorthwindUi.Text("Move order 1 to", bold: true),
                _customer,
                new HorizontalStackLayout
                {
                    Spacing = 6,
                    Children = { _forceFailure, NorthwindUi.Text("Force a failure part-way") },
                },
                transfer,
            },
        };
        Body.Add(NorthwindUi.Card(options, 16));
        Body.Add(NorthwindUi.Card(new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                NorthwindUi.Text("Stored values", 18, bold: true),
                NorthwindUi.Text("Order 1 customer", muted: true),
                _customerValue,
                NorthwindUi.Divider(),
                NorthwindUi.Text("Chai units in stock", muted: true),
                _stock,
            },
        }, 16));
    }

    internal override Task OpenAsync() => RunAsync(async token =>
    {
        await using NorthwindContext context = await _contexts.CreateDbContextAsync(token);
        _customers = await context.Customers.OrderBy(c => c.CompanyName)
            .Select(c => new CustomerOption(c.Id, c.CompanyName)).ToListAsync(token);
        _customer.ItemsSource = _customers.ConvertAll(c => c.Company);
        _customer.SelectedIndex = _customers.FindIndex(c => c.Id == "ANATR");
        await ReadBackAsync(token);
    });

    private async Task TransferAsync(CancellationToken token)
    {
        if (_customer.SelectedIndex < 0)
        {
            ShowStatus("Choose a customer first.");
            return;
        }

        CustomerOption target = _customers[_customer.SelectedIndex];
        try
        {
            await using NorthwindContext context = await _contexts.CreateDbContextAsync(token);
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(token);
            try
            {
                Order order = await context.Orders.SingleAsync(o => o.Id == 1, token);
                Product product = await context.Products.SingleAsync(p => p.Id == 1, token);
                order.CustomerId = target.Id;
                product.UnitsInStock--;
                await context.SaveChangesAsync(token);
                if (_forceFailure.IsChecked)
                {
                    order.CustomerId = "ZZZZZ";
                    await context.SaveChangesAsync(token);
                }

                await transaction.CommitAsync(token);
                ShowStatus($"Committed. Order 1 belongs to {target.Company}, and stock fell by one.");
            }
            catch (Exception exception) when (!token.IsCancellationRequested)
            {
                await transaction.RollbackAsync(token);
                ShowStatus($"Rolled back. {exception.GetBaseException().Message}");
            }
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                await ReadBackAsync(token);
            }
        }
    }

    private async Task ReadBackAsync(CancellationToken token)
    {
        await using NorthwindContext context = await _contexts.CreateDbContextAsync(token);
        _customerValue.Text = (await context.Orders.AsNoTracking().SingleAsync(o => o.Id == 1, token)).CustomerId;
        int stock = (await context.Products.AsNoTracking().SingleAsync(p => p.Id == 1, token)).UnitsInStock;
        _stock.Text = stock.ToString(System.Globalization.CultureInfo.CurrentCulture);
    }
}
