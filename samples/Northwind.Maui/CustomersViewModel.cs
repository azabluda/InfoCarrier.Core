// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.EntityFrameworkCore;
using Northwind.Shared;
using Northwind.Shared.Model;

namespace Northwind.Maui;

internal sealed record CustomerRow(string Id, string Company, string? City, string? Country)
{
    public override string ToString() => $"{Id}, {Company}, {City}, {Country}";
}

internal sealed class CustomersViewModel(IDbContextFactory<NorthwindContext> contexts) : PagedViewModel<CustomerRow>(contexts)
{
    private string _company = "";
    private string _country = "";

    public Task OpenAsync() => RunAsync(token => LoadAsync(0, 0, false, token));

    public Task FilterAsync(string? company, string? country) => RunAsync(async token =>
    {
        string companyFilter = company?.Trim() ?? "";
        string countryFilter = country?.Trim() ?? "";
        await LoadAsync(0, SortColumn, Descending, companyFilter, countryFilter, token);
        _company = companyFilter;
        _country = countryFilter;
    });

    protected override Task LoadAsync(int page, int sort, bool descending, CancellationToken token) =>
        LoadAsync(page, sort, descending, _company, _country, token);

    private async Task LoadAsync(int page, int sort, bool descending, string company, string country, CancellationToken token)
    {
        await using NorthwindContext context = await Contexts.CreateDbContextAsync(token);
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
        IOrderedQueryable<Customer> ordered = sort switch
        {
            1 => Ordered(query, c => c.CompanyName, descending).ThenBy(c => c.Id),
            2 => Ordered(query, c => c.City, descending).ThenBy(c => c.Id),
            3 => Ordered(query, c => c.Country, descending).ThenBy(c => c.Id),
            _ => Ordered(query, c => c.Id, descending),
        };
        List<CustomerRow> rows = await ordered.Skip(page * PageSize).Take(PageSize)
            .Select(c => new CustomerRow(c.Id, c.CompanyName, c.City, c.Country))
            .ToListAsync(token);
        UpdatePage(rows, total, page, sort, descending);
    }
}
