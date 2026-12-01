// Licensed under the MIT license. See license.txt file in the project root for license information.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Northwind.Client.Wire;
using Northwind.Maui.Customers;
using Northwind.Maui.Diagnostics;
using Northwind.Maui.Orders;
using Northwind.Maui.Transfer;
using Northwind.Shared;

namespace Northwind.Maui;

internal enum NorthwindSection
{
    Customers,
    Orders,
    Transfer,
}

internal sealed partial class NorthwindViewModel(IDbContextFactory<NorthwindContext> contexts, WireLog log, IDispatcher dispatcher)
    : ObservableObject, IAsyncDisposable
{
    private SampleViewModel? _pane;
    private Task _navigationTask = Task.CompletedTask;
    private NorthwindSection? _selected;
    private bool _canNavigate = true;
    private bool _closed;

    public WireLogViewModel Wire { get; } = new(log, dispatcher);
    public SampleViewModel[] Panes => _pane is { } pane ? [pane] : [];
    public bool CanNavigate { get => _canNavigate; private set => SetProperty(ref _canNavigate, value); }

    [RelayCommand]
    internal Task NavigateAsync(NorthwindSection section)
    {
        if (!_closed && CanNavigate && section != _selected)
        {
            _navigationTask = OpenAsync(section);
        }

        return _navigationTask;
    }

    private async Task OpenAsync(NorthwindSection section)
    {
        CanNavigate = false;
        try
        {
            if (_pane is not null)
            {
                await _pane.DisposeAsync();
                _pane = null;
            }

            if (_closed)
            {
                return;
            }

            _selected = section;
            _pane = section switch
            {
                NorthwindSection.Customers => new CustomersViewModel(contexts),
                NorthwindSection.Orders => new OrdersViewModel(contexts),
                NorthwindSection.Transfer => new TransferViewModel(contexts),
                _ => throw new ArgumentOutOfRangeException(nameof(section)),
            };
            OnPropertyChanged(nameof(Panes));
            await _pane.OpenAsync();
        }
        finally
        {
            CanNavigate = true;
        }
    }

    public async ValueTask DisposeAsync()
    {
        _closed = true;
        Wire.Dispose();
        if (_pane is not null)
        {
            await _pane.DisposeAsync();
        }

        await _navigationTask;
    }
}
