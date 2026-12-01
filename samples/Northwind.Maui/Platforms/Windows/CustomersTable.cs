// Licensed under the MIT license. See license.txt file in the project root for license information.

using System.ComponentModel;
using Microsoft.Maui.Handlers;
using WinUI.TableView;
using NativeBinding = Microsoft.UI.Xaml.Data.Binding;
using NativeGridLength = Microsoft.UI.Xaml.GridLength;
using NativeGridUnitType = Microsoft.UI.Xaml.GridUnitType;
using TableView = WinUI.TableView.TableView;

namespace Northwind.Maui;

internal sealed class CustomersTable(CustomersViewModel model) : View
{
    internal CustomersViewModel Model { get; } = model;
}

internal sealed class CustomersTableHandler() : ViewHandler<CustomersTable, TableView>(ViewMapper)
{
    private bool _sortQueued;
    private CustomersViewModel Model => VirtualView.Model;

    protected override TableView CreatePlatformView()
    {
        var table = new TableView
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            SelectionUnit = TableViewSelectionUnit.Row,
            CanGroupColumns = false,
            CanFilterColumns = false,
            ShowSortableColumnIcon = true,
            Columns =
            {
                Column("Id", nameof(CustomerRow.Id), 1, 0),
                Column("Company", nameof(CustomerRow.Company), 2.8, CustomersViewModel.CompanyColumn, canFilter: true),
                Column("City", nameof(CustomerRow.City), 1.5, 2),
                Column("Country", nameof(CustomerRow.Country), 1.25, CustomersViewModel.CountryColumn, canFilter: true),
            },
        };
        table.FilterHandler = new CustomerFilterHandler(Model, table);
        return table;
    }

    protected override void ConnectHandler(TableView platformView)
    {
        base.ConnectHandler(platformView);
        platformView.Sorting += OnSorting;
        platformView.ClearSorting += OnClearSorting;
        Model.PropertyChanged += OnModelChanged;
        UpdateRows();
        platformView.CanFilterColumns = Model.Companies is not null;
    }

    protected override void DisconnectHandler(TableView platformView)
    {
        Model.PropertyChanged -= OnModelChanged;
        platformView.Sorting -= OnSorting;
        platformView.ClearSorting -= OnClearSorting;
        base.DisconnectHandler(platformView);
    }

    private static TableViewTextColumn Column(string header, string property, double width, int index, bool canFilter = false) => new()
    {
        Header = header,
        Tag = index,
        Binding = new NativeBinding { Path = new Microsoft.UI.Xaml.PropertyPath(property) },
        SortMemberPath = nameof(CustomerRow.ServerSortKey),
        Width = new NativeGridLength(width, NativeGridUnitType.Star),
        CanFilter = canFilter,
    };

    private void OnSorting(object? sender, TableViewSortingEventArgs args)
    {
        if (Model.Busy || _sortQueued)
        {
            args.Handled = true;
            return;
        }

        var table = (TableView)sender!;
        CustomersViewModel model = Model;
        _sortQueued = table.DispatcherQueue.TryEnqueue(async () =>
        {
            _sortQueued = false;
            // The library supplies the new direction on the column after the event returns.
            SortDirection? direction = args.Column.SortDirection;
            await model.SortAsync(direction is null ? 0 : (int)args.Column.Tag, direction == SortDirection.Descending);
            if (ReferenceEquals(PlatformView, table))
            {
                UpdateSortIndicators();
            }
        });
        args.Handled = !_sortQueued;
    }

    private async void OnClearSorting(object? sender, TableViewClearSortingEventArgs args)
    {
        if (_sortQueued)
        {
            return;
        }

        args.Handled = true;
        if (Model.SortColumn != 0 || Model.Descending)
        {
            await Model.SortAsync(0, false);
        }
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(CustomersViewModel.Rows))
        {
            UpdateRows();
        }
        else if (args.PropertyName == nameof(CustomersViewModel.Companies))
        {
            PlatformView.CanFilterColumns = Model.Companies is not null;
        }
    }

    private void UpdateRows()
    {
        PlatformView.ItemsSource = Model.Rows;
        UpdateSortIndicators();
    }

    private void UpdateSortIndicators()
    {
        foreach (TableViewColumn column in PlatformView.Columns)
        {
            column.SortDirection = (int)column.Tag == Model.SortColumn
                ? Model.Descending ? SortDirection.Descending : SortDirection.Ascending
                : null;
        }
    }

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
