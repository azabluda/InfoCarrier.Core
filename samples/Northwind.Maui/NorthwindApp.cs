// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebView.Maui;
using Northwind.Client;

namespace Northwind.Maui;

internal sealed class NorthwindApp : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var webView = new BlazorWebView
        {
            HostPage = "wwwroot/index.html",
            RootComponents =
            {
                new RootComponent { Selector = "head::after", ComponentType = typeof(HeadOutlet) },
                new RootComponent { Selector = "#app", ComponentType = typeof(App) },
            },
        };

        return new Window(new ContentPage { Content = webView })
        {
            Title = "Northwind",
        };
    }
}
