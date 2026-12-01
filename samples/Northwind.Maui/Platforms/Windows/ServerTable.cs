// Licensed under the MIT license. See license.txt file in the project root for license information.

using System.ComponentModel;
using Microsoft.Maui.Handlers;
using WinUI.TableView;
using NativeBinding = Microsoft.UI.Xaml.Data.Binding;
using NativeGridLength = Microsoft.UI.Xaml.GridLength;
using NativeGridUnitType = Microsoft.UI.Xaml.GridUnitType;
using TableView = WinUI.TableView.TableView;

namespace Northwind.Maui;

internal abstract class ServerTable<TRow>(PagedViewModel<TRow> model) : View
{
    internal PagedViewModel<TRow> Model { get; } = model;
}

internal abstract class ServerTableHandler<TView, TRow>() : ViewHandler<TView, TableView>(ViewMapper)
    where TView : ServerTable<TRow>
{
    private bool _sortQueued;
    private PagedViewModel<TRow> Model => VirtualView.Model;
    protected abstract string SortKeyPath { get; }

    protected override TableView CreatePlatformView() => new()
    {
        AutoGenerateColumns = false,
        IsReadOnly = true,
        SelectionUnit = TableViewSelectionUnit.Row,
        CanGroupColumns = false,
        CanFilterColumns = false,
        ShowSortableColumnIcon = true,
    };

    protected override void ConnectHandler(TableView platformView)
    {
        base.ConnectHandler(platformView);
        platformView.Sorting += OnSorting;
        platformView.ClearSorting += OnClearSorting;
        Model.PropertyChanged += OnModelChanged;
        UpdateRows();
    }

    protected override void DisconnectHandler(TableView platformView)
    {
        Model.PropertyChanged -= OnModelChanged;
        platformView.Sorting -= OnSorting;
        platformView.ClearSorting -= OnClearSorting;
        base.DisconnectHandler(platformView);
    }

    protected TableViewTextColumn Column(string header, string property, double width, int index, bool canFilter = false) => new()
    {
        Header = header,
        Tag = index,
        Binding = new NativeBinding { Path = new Microsoft.UI.Xaml.PropertyPath(property) },
        SortMemberPath = SortKeyPath,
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
        PagedViewModel<TRow> model = Model;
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

    protected virtual void OnModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(Model.Rows))
        {
            UpdateRows();
        }
    }

    protected virtual void UpdateRows()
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
}
