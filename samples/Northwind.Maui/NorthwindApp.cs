// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.EntityFrameworkCore;
using Northwind.Client.Wire;
using Northwind.Shared;
using Syncfusion.Maui.Toolkit.Themes;

namespace Northwind.Maui;

internal sealed partial class NorthwindApp : Application
{
    private readonly IDbContextFactory<NorthwindContext> _contexts;
    private readonly WireLog _wire;
    private readonly SyncfusionThemeResourceDictionary _toolkitTheme = new();

    public NorthwindApp(IDbContextFactory<NorthwindContext> contexts, WireLog wire)
    {
        InitializeComponent();
        _contexts = contexts;
        _wire = wire;
        Resources.MergedDictionaries.Add(_toolkitTheme);
        RequestedThemeChanged += (_, args) => ApplyToolkitTheme(args.RequestedTheme);
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        ApplyToolkitTheme(RequestedTheme);
        var template = (DataTemplate)Resources["NorthwindWindow"];
        var window = (Window)template.CreateContent();
        var model = new NorthwindViewModel(_contexts, _wire, window.Dispatcher);
        window.Page!.BindingContext = model;
        window.Page.Loaded += async (_, _) => await model.NavigateAsync(NorthwindSection.Customers);
        WinUI.WindowAppearance.Attach(window);
        window.Destroying += async (_, _) => await model.DisposeAsync();
        return window;
    }

    private void ApplyToolkitTheme(AppTheme theme) =>
        _toolkitTheme.VisualTheme = theme == AppTheme.Dark ? SfVisuals.MaterialDark : SfVisuals.MaterialLight;
}
