// Licensed under the MIT license. See license.txt file in the project root for license information.

namespace Northwind.Maui;

internal static class NorthwindUi
{
    internal const string CustomersTitle = "👥 Customers";
    internal const string OrdersTitle = "🧾 Orders";
    internal const string TransferTitle = "🔄 Transfer";

    internal static Label Text(string text = "", double size = 14, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
        VerticalTextAlignment = TextAlignment.Center,
    };

    internal static Button Action(string text) => new()
    {
        Text = text,
        HorizontalOptions = LayoutOptions.Start,
    };

    internal static Button SurfaceAction(string automationId) => new()
    {
        AutomationId = automationId,
        // A nonzero alpha makes the full surface hit-testable on Windows.
        BackgroundColor = Color.FromArgb("#01000000"),
        BorderWidth = 0,
        Padding = 0,
    };

    internal static Border Card(View content, Thickness padding = default) => new()
    {
        Padding = padding,
        Content = content,
    };
}
