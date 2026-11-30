// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.EntityFrameworkCore;
using Northwind.Client.Wire;
using Northwind.Shared;

namespace Northwind.Maui;

internal sealed class NorthwindApp(IDbContextFactory<NorthwindContext> contexts, WireLog wire) : Application
{
    private readonly IDbContextFactory<NorthwindContext> _contexts = contexts;
    private readonly WireLog _wire = wire;

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var titleBar = new TitleBar { Title = "InfoCarrier.Core / Northwind", Icon = "iconLogo.targetsize-32.png" };
        var page = new NorthwindPage(_contexts, _wire);
        var window = new Window(page)
        {
            Title = titleBar.Title,
            TitleBar = titleBar,
            MinimumWidth = 1000,
            MinimumHeight = 600,
        };
        WinUI.WindowAppearance.Attach(window, titleBar, this);
        window.Destroying += async (_, _) => await page.CloseAsync();
        return window;
    }
}
