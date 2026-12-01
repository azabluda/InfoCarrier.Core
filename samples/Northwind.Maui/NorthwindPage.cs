// Licensed under the MIT license. See license.txt file in the project root for license information.

using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Northwind.Client.Wire;
using Northwind.Shared;
using Northwind.Maui.Customers;
using Northwind.Maui.Diagnostics;
using Northwind.Maui.Orders;
using Northwind.Maui.Transfer;

namespace Northwind.Maui;

internal sealed class NorthwindPage : ContentPage
{
    private readonly IDbContextFactory<NorthwindContext> _contexts;
    private readonly VerticalStackLayout _navigation = new() { Padding = 12, Spacing = 6 };
    private readonly ContentView _content = new();
    private readonly WireLogViewModel _wire;
    private SampleViewModel? _model;
    private Task _navigationTask = Task.CompletedTask;
    private int _selected = -1;
    private bool _closed;

    internal NorthwindPage(IDbContextFactory<NorthwindContext> contexts, WireLog wire)
    {
        _contexts = contexts;
        _wire = new WireLogViewModel(wire, Dispatcher);
        AddNavigation("👥 Customers", "CustomersTab", 0);
        AddNavigation("🧾 Order", "OrdersTab", 1);
        AddNavigation("🔄 Transfer", "TransferTab", 2);

        var layout = new Grid
        {
            ColumnDefinitions = { new(138), new(GridLength.Star), new(315) },
        };
        layout.Add(_navigation);
        layout.Add(_content, 1);
        layout.Add(new WireView(_wire), 2);
        Content = layout;
        Loaded += async (_, _) => await NavigateAsync(0);
    }

    private void AddNavigation(string text, string id, int index)
    {
        var button = new Button
        {
            Text = text,
            AutomationId = id,
            Command = new AsyncRelayCommand(() => NavigateAsync(index)),
        };
        _navigation.Add(button);
    }

    private Task NavigateAsync(int index)
    {
        if (!_closed && _navigationTask.IsCompleted && index != _selected)
        {
            _navigationTask = OpenAsync(index);
        }

        return _navigationTask;
    }

    private async Task OpenAsync(int index)
    {
        _navigation.IsEnabled = false;
        try
        {
            if (_model is not null)
            {
                await _model.DisposeAsync();
                _model = null;
            }

            if (_closed)
            {
                return;
            }

            _selected = index;
            switch (index)
            {
                case 0:
                    var customers = new CustomersViewModel(_contexts);
                    _model = customers;
                    _content.Content = new CustomersView(customers);
                    await customers.OpenAsync();
                    break;
                case 1:
                    var orders = new OrdersViewModel(_contexts);
                    _model = orders;
                    _content.Content = new OrdersView(orders);
                    await orders.OpenAsync();
                    break;
                default:
                    var transfer = new TransferViewModel(_contexts);
                    _model = transfer;
                    _content.Content = new TransferView(transfer);
                    await transfer.OpenAsync();
                    break;
            }
        }
        finally
        {
            _navigation.IsEnabled = true;
        }
    }

    internal async Task CloseAsync()
    {
        _closed = true;
        _wire.Dispose();
        if (_model is not null)
        {
            await _model.DisposeAsync();
        }
        await _navigationTask;
    }
}
