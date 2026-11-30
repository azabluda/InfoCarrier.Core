// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.EntityFrameworkCore;
using Northwind.Shared;
using Northwind.Shared.Model;

namespace Northwind.Maui;

internal sealed class CustomersPane : SamplePane
{
    private sealed record CustomerRow(string Id, string Company, string City, string Country);

    private readonly IDbContextFactory<NorthwindContext> _contexts;
    private readonly PagedTable _table = new(["Id", "Company", "City", "Country"], [1, 2.8, 1.5, 1.25]);
    private readonly Entry _company = new() { Placeholder = "Company contains", AutomationId = "CompanyFilter" };
    private readonly Entry _country = new() { Placeholder = "Country contains", AutomationId = "CountryFilter" };
    private string _companyFilter = "";
    private string _countryFilter = "";

    internal CustomersPane(IDbContextFactory<NorthwindContext> contexts)
        : base(NorthwindUi.CustomersTitle, "Filter, sort, and page through customers on the server.")
    {
        _contexts = contexts;
        var fields = new Grid
        {
            ColumnSpacing = 8,
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto),
            },
        };
        Button apply = NorthwindUi.Action("Filter", primary: true);
        Button clear = NorthwindUi.Action("Clear filters");
        apply.Clicked += async (_, _) => await ApplyAsync();
        _company.Completed += async (_, _) => await ApplyAsync();
        _country.Completed += async (_, _) => await ApplyAsync();
        clear.Clicked += async (_, _) => await ApplyAsync(clear: true);
        fields.Add(_company, 0, 0);
        fields.Add(_country, 1, 0);
        fields.Add(apply, 2, 0);
        fields.Add(clear, 3, 0);
        _table.Changed += page => RunAsync(token => LoadAsync(page, _companyFilter, _countryFilter, token), showBusy: false);
        Body.Add(fields);
        Body.Add(_table);
    }

    internal override Task OpenAsync() =>
        RunAsync(token => LoadAsync(_table.Page, _companyFilter, _countryFilter, token));

    private Task ApplyAsync(bool clear = false) => RunAsync(async token =>
    {
        if (clear)
        {
            _company.Text = _country.Text = "";
        }

        string company = _company.Text?.Trim() ?? "";
        string country = _country.Text?.Trim() ?? "";
        await LoadAsync(_table.Page with { Index = 0 }, company, country, token);
        _companyFilter = company;
        _countryFilter = country;
    });

    private async Task LoadAsync(TablePage page, string company, string country, CancellationToken token)
    {
        await using NorthwindContext context = await _contexts.CreateDbContextAsync(token);
        IQueryable<Customer> query = context.Customers;
        if (company.Length > 0)
        {
            query = query.Where(customer => customer.CompanyName.Contains(company));
        }
        if (country.Length > 0)
        {
            query = query.Where(customer => customer.Country.Contains(country));
        }

        int total = await query.CountAsync(token);
        List<CustomerRow> rows = await Sort(query, page)
            .Skip(page.Index * PagedTable.PageSize).Take(PagedTable.PageSize)
            .Select(c => new CustomerRow(c.Id, c.CompanyName, c.City, c.Country))
            .ToListAsync(token);
        _table.Draw(rows.ConvertAll(row => new TableRow([row.Id, row.Company, row.City, row.Country])), total, page);
    }

    private static IOrderedQueryable<Customer> Sort(IQueryable<Customer> query, TablePage page) => page.SortColumn switch
    {
        1 => Ordered(query, c => c.CompanyName, page.Ascending).ThenBy(c => c.Id),
        2 => Ordered(query, c => c.City, page.Ascending).ThenBy(c => c.Id),
        3 => Ordered(query, c => c.Country, page.Ascending).ThenBy(c => c.Id),
        _ => Ordered(query, c => c.Id, page.Ascending),
    };

    private static IOrderedQueryable<Customer> Ordered<TKey>(
        IQueryable<Customer> query, System.Linq.Expressions.Expression<Func<Customer, TKey>> key, bool ascending) =>
        ascending ? query.OrderBy(key) : query.OrderByDescending(key);
}
