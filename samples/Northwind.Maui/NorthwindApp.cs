// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.EntityFrameworkCore;
using Northwind.Client.Wire;
using Northwind.Shared;
using Syncfusion.Maui.Toolkit.Themes;

namespace Northwind.Maui;

internal sealed class NorthwindApp : Application
{
    private readonly IDbContextFactory<NorthwindContext> _contexts;
    private readonly WireLog _wire;
    private readonly SyncfusionThemeResourceDictionary _toolkitTheme = new();

    public NorthwindApp(IDbContextFactory<NorthwindContext> contexts, WireLog wire)
    {
        _contexts = contexts;
        _wire = wire;
        Resources.MergedDictionaries.Add(_toolkitTheme);
        RequestedThemeChanged += (_, args) => ApplyToolkitTheme(args.RequestedTheme);
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        ApplyToolkitTheme(RequestedTheme);
        var page = new NorthwindPage(_contexts, _wire);
        var titleBar = new TitleBar
        {
            Title = "InfoCarrier.Core / Northwind",
            Icon = "iconLogo.targetsize-32.png",
        };
        var window = new Window(page)
        {
            Title = titleBar.Title,
            TitleBar = titleBar,
            MinimumWidth = 1000,
            MinimumHeight = 600,
        };
        WinUI.WindowAppearance.Attach(window);
        window.Destroying += async (_, _) => await page.CloseAsync();
        return window;
    }

    private void ApplyToolkitTheme(AppTheme theme) =>
        _toolkitTheme.VisualTheme = theme == AppTheme.Dark ? SfVisuals.MaterialDark : SfVisuals.MaterialLight;
}
