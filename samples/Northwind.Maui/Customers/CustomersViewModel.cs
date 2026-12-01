// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.EntityFrameworkCore;
using Northwind.Shared;
using Northwind.Shared.Model;

namespace Northwind.Maui.Customers;

[WinRT.GeneratedBindableCustomProperty]
internal sealed partial record CustomerRow(string Id, string Company, string? City, string? Country)
{
    // Let the grid update its sort indicator while preserving the order returned by the server.
    public int ServerSortKey => 0;
}

internal sealed class CustomersViewModel(IDbContextFactory<NorthwindContext> contexts) : PagedViewModel<CustomerRow>(contexts)
{
    internal const int CompanyColumn = 1;
    internal const int CountryColumn = 3;

    internal string?[]? Companies { get; private set; }
    internal string?[]? Countries { get; private set; }
    internal string?[]? CompanyFilter { get; private set; }
    internal string?[]? CountryFilter { get; private set; }

    public override Task OpenAsync() => RunAsync(async token =>
    {
        await LoadAsync(0, 0, false, token);
        await using NorthwindContext context = await Contexts.CreateDbContextAsync(token);
        // The flyout needs options from the full dataset, including rows on other pages.
        var values = await context.Customers.Select(c => new { c.CompanyName, c.Country }).Distinct().ToListAsync(token);
        Companies = Choices(values.Select(c => c.CompanyName));
        Countries = Choices(values.Select(c => c.Country));
        OnPropertyChanged(nameof(Companies));
    });

    private static string?[] Choices(IEnumerable<string?> values) =>
        values.Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToArray();

    public Task FilterAsync(string?[]? companies, string?[]? countries) => RunAsync(async token =>
    {
        await LoadAsync(0, SortColumn, Descending, companies, countries, token);
        CompanyFilter = companies;
        CountryFilter = countries;
    });

    protected override Task LoadAsync(int page, int sort, bool descending, CancellationToken token) =>
        LoadAsync(page, sort, descending, CompanyFilter, CountryFilter, token);

    private async Task LoadAsync(int page, int sort, bool descending,
        string?[]? companies, string?[]? countries, CancellationToken token)
    {
        await using NorthwindContext context = await Contexts.CreateDbContextAsync(token);
        IQueryable<Customer> query = context.Customers;
        if (companies is not null)
        {
            query = query.Where(customer => companies.Contains(customer.CompanyName));
        }

        if (countries is not null)
        {
            query = query.Where(customer => countries.Contains(customer.Country));
        }

        int total = await query.CountAsync(token);
        IOrderedQueryable<Customer> ordered = sort switch
        {
            CompanyColumn => Ordered(query, c => c.CompanyName, descending).ThenBy(c => c.Id),
            2 => Ordered(query, c => c.City, descending).ThenBy(c => c.Id),
            CountryColumn => Ordered(query, c => c.Country, descending).ThenBy(c => c.Id),
            _ => Ordered(query, c => c.Id, descending),
        };
        List<CustomerRow> rows = await ordered.Skip(page * PageSize).Take(PageSize)
            .Select(c => new CustomerRow(c.Id, c.CompanyName, c.City, c.Country))
            .ToListAsync(token);
        UpdatePage(rows, total, page, sort, descending);
    }
}
