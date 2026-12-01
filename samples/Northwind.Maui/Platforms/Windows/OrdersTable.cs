// Licensed under the MIT license. See license.txt file in the project root for license information.

using System.ComponentModel;
using Northwind.Maui.Orders;
using NativeSelectionChangedEventArgs = Microsoft.UI.Xaml.Controls.SelectionChangedEventArgs;
using TableView = WinUI.TableView.TableView;

namespace Northwind.Maui;

internal sealed class OrdersTable : ServerTable<OrderRow>;

internal sealed class OrdersTableHandler : ServerTableHandler<OrdersTable, OrderRow>
{
    private bool _updatingSelection;
    protected override string SortKeyPath => nameof(OrderRow.ServerSortKey);

    protected override TableView CreatePlatformView()
    {
        TableView table = base.CreatePlatformView();
        table.SelectionMode = Microsoft.UI.Xaml.Controls.ListViewSelectionMode.Single;
        table.Columns.Add(Column("Order", nameof(OrderRow.Id), 1, 0));
        table.Columns.Add(Column("Customer", nameof(OrderRow.Company), 2.4, 1));
        table.Columns.Add(Column("Placed", nameof(OrderRow.PlacedDate), 1.65, 2));
        return table;
    }

    protected override void ConnectHandler(TableView platformView)
    {
        base.ConnectHandler(platformView);
        platformView.SelectionChanged += OnSelectionChanged;
    }

    protected override void DisconnectHandler(TableView platformView)
    {
        platformView.SelectionChanged -= OnSelectionChanged;
        base.DisconnectHandler(platformView);
    }

    protected override void OnModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        base.OnModelChanged(sender, args);
        if (args.PropertyName == nameof(OrdersViewModel.OrderId))
        {
            SyncSelection();
        }
    }

    protected override void UpdateRows()
    {
        _updatingSelection = true;
        try
        {
            base.UpdateRows();
        }
        finally
        {
            _updatingSelection = false;
        }

        SyncSelection();
    }

    private async void OnSelectionChanged(object sender, NativeSelectionChangedEventArgs args)
    {
        if (_updatingSelection || Model is not OrdersViewModel model || args.AddedItems.FirstOrDefault() is not OrderRow row)
        {
            return;
        }

        await model.SelectAsync(row.Id);
        if (ReferenceEquals(PlatformView, sender) && ReferenceEquals(Model, model))
        {
            SyncSelection();
        }
    }

    private void SyncSelection()
    {
        _updatingSelection = true;
        try
        {
            PlatformView.SelectedItem = Model is OrdersViewModel model
                ? model.Rows.FirstOrDefault(row => row.Id == model.OrderId)
                : null;
        }
        finally
        {
            _updatingSelection = false;
        }
    }
}
