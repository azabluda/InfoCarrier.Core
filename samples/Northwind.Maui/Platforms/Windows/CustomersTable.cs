// Licensed under the MIT license. See license.txt file in the project root for license information.

using System.ComponentModel;
using Northwind.Maui.Customers;
using WinUI.TableView;
using TableView = WinUI.TableView.TableView;

namespace Northwind.Maui;

internal sealed class CustomersTable : ServerTable<CustomerRow>;

internal sealed class CustomersTableHandler : ServerTableHandler<CustomersTable, CustomerRow>
{
    protected override string SortKeyPath => nameof(CustomerRow.ServerSortKey);

    protected override TableView CreatePlatformView()
    {
        TableView table = base.CreatePlatformView();
        table.Columns.Add(Column("Id", nameof(CustomerRow.Id), 1, 0));
        table.Columns.Add(Column("Company", nameof(CustomerRow.Company), 2.8, CustomersViewModel.CompanyColumn, canFilter: true));
        table.Columns.Add(Column("City", nameof(CustomerRow.City), 1.5, 2));
        table.Columns.Add(Column("Country", nameof(CustomerRow.Country), 1.25, CustomersViewModel.CountryColumn, canFilter: true));
        return table;
    }

    protected override void OnTableModelChanged()
    {
        base.OnTableModelChanged();
        if (Model is CustomersViewModel model)
        {
            PlatformView.FilterHandler = new CustomerFilterHandler(model, PlatformView);
        }

        UpdateFilterAvailability();
    }

    protected override void OnModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        base.OnModelChanged(sender, args);
        if (args.PropertyName == nameof(CustomersViewModel.Companies))
        {
            UpdateFilterAvailability();
        }
    }

    private void UpdateFilterAvailability() =>
        PlatformView.CanFilterColumns = Model is CustomersViewModel { Companies: not null };

    private sealed class CustomerFilterHandler(CustomersViewModel model, TableView table) : IColumnFilterHandler
    {
        public IDictionary<TableViewColumn, ICollection<object?>> SelectedValues { get; } =
            new Dictionary<TableViewColumn, ICollection<object?>>();

        public IList<TableViewFilterItem> GetFilterItems(TableViewColumn column, string? searchText)
        {
            bool company = (int)column.Tag == CustomersViewModel.CompanyColumn;
            string?[] available = (company ? model.Companies : model.Countries) ?? [];
            string?[]? applied = company ? model.CompanyFilter : model.CountryFilter;
            bool searching = !string.IsNullOrEmpty(searchText);
            return available.Where(value => !searching || value?.Contains(searchText!, StringComparison.OrdinalIgnoreCase) == true)
                .Select(value => new TableViewFilterItem(searching || applied is null || applied.Contains(value), value, 0))
                .ToList();
        }

        public async void ApplyFilter(TableViewColumn column)
        {
            string?[] values = SelectedValues[column].Select(value => (string?)value).ToArray();
            if ((int)column.Tag == CustomersViewModel.CompanyColumn)
            {
                await UpdateFiltersAsync(values, model.CountryFilter);
            }
            else
            {
                await UpdateFiltersAsync(model.CompanyFilter, values);
            }
        }

        public async void ClearFilter(TableViewColumn? column)
        {
            await UpdateFiltersAsync(
                column?.Tag is CustomersViewModel.CountryColumn ? model.CompanyFilter : null,
                column?.Tag is CustomersViewModel.CompanyColumn ? model.CountryFilter : null);
        }

        // All matching has already happened on the server.
        public bool Filter(TableViewColumn column, object? item) => true;

        private async Task UpdateFiltersAsync(string?[]? companies, string?[]? countries)
        {
            await model.FilterAsync(companies, countries);
            foreach (TableViewColumn column in table.Columns.Where(column => column.CanFilter))
            {
                string?[]? values = (int)column.Tag == CustomersViewModel.CompanyColumn ? model.CompanyFilter : model.CountryFilter;
                column.IsFiltered = values is not null;
                if (values is null)
                {
                    SelectedValues.Remove(column);
                }
                else
                {
                    SelectedValues[column] = values.Cast<object?>().ToArray();
                }
            }
        }
    }
}
