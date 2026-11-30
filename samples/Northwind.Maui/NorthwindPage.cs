// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.EntityFrameworkCore;
using Northwind.Client.Wire;
using Northwind.Shared;

namespace Northwind.Maui;

internal sealed class NorthwindPage : ContentPage
{
    private readonly IDbContextFactory<NorthwindContext> _contexts;
    private readonly VerticalStackLayout _navigation;
    private readonly Button[] _tabs;
    private readonly ContentView _content = new();
    private readonly WirePanel _wire;
    private SamplePane? _pane;
    private bool _switching;
    private bool _closed;
    private int _selected = -1;

    internal NorthwindPage(IDbContextFactory<NorthwindContext> contexts, WireLog wire)
    {
        _contexts = contexts;
        _wire = new WirePanel(wire);
        _navigation = new VerticalStackLayout { Padding = 12, Spacing = 8 };
        NorthwindUi.Surface(_navigation);
        _tabs =
        [
            AddTab(NorthwindUi.CustomersTitle, "CustomersTab", 0),
            AddTab(NorthwindUi.OrdersTitle, "OrdersTab", 1),
            AddTab(NorthwindUi.TransferTitle, "TransferTab", 2),
        ];

        var layout = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(156)),
                new ColumnDefinition(new GridLength(1, GridUnitType.Star)),
                new ColumnDefinition(new GridLength(330)),
            },
        };
        NorthwindUi.Canvas(layout);
        layout.Add(_navigation, 0, 0);
        layout.Add(_content, 1, 0);
        layout.Add(_wire, 2, 0);
        layout.SizeChanged += (_, _) => layout.ColumnDefinitions[2].Width =
            new GridLength(Math.Clamp(layout.Width * .28, 300, 410));
        Content = layout;
        Loaded += async (_, _) => await OpenAsync(0);
    }

    internal async Task CloseAsync()
    {
        _closed = true;
        _wire.Detach();
        if (_pane is not null)
        {
            await _pane.CloseAsync();
        }
    }

    private Button AddTab(string title, string id, int index)
    {
        Button tab = NorthwindUi.Action(title);
        tab.AutomationId = id;
        tab.HorizontalOptions = LayoutOptions.Fill;
        tab.Clicked += async (_, _) => await OpenAsync(index);
        _navigation.Add(tab);
        return tab;
    }

    private async Task OpenAsync(int index)
    {
        if (_closed || _switching || _selected == index)
        {
            return;
        }

        _switching = true;
        _navigation.IsEnabled = false;
        try
        {
            if (_pane is not null)
            {
                await _pane.CloseAsync();
            }

            if (_closed)
            {
                return;
            }

            _pane = index switch
            {
                0 => new CustomersPane(_contexts),
                1 => new OrdersPane(_contexts),
                _ => new TransferPane(_contexts),
            };
            _selected = index;
            for (int i = 0; i < _tabs.Length; i++)
            {
                NorthwindUi.Select(_tabs[i], i == index);
            }

            _content.Content = _pane;
            await _pane.OpenAsync();
        }
        finally
        {
            _switching = false;
            _navigation.IsEnabled = true;
        }
    }
}
