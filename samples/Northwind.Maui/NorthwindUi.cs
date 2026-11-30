// Licensed under the MIT license. See license.txt file in the project root for license information.

namespace Northwind.Maui;

internal static class NorthwindUi
{
    internal const string CustomersTitle = "👥 Customers";
    internal const string OrdersTitle = "🧾 Orders";
    internal const string TransferTitle = "🔄 Transfer";

    private static readonly Color LightSurface = Color.FromArgb("#FFFFFF");
    private static readonly Color DarkSurface = Color.FromArgb("#292929");
    private static readonly Color LightText = Color.FromArgb("#242424");
    private static readonly Color DarkText = Color.FromArgb("#F5F5F5");
    private static readonly Color LightMuted = Color.FromArgb("#575757");
    private static readonly Color DarkMuted = Color.FromArgb("#BDBDBD");
    private static readonly Color LightStroke = Color.FromArgb("#DADADA");
    private static readonly Color DarkStroke = Color.FromArgb("#484848");
    private static readonly Color LightSelected = Color.FromArgb("#E6F2FC");
    private static readonly Color DarkSelected = Color.FromArgb("#163A58");

    internal static void Surface(VisualElement view) =>
        view.SetAppThemeColor(VisualElement.BackgroundColorProperty, LightSurface, DarkSurface);

    internal static void Canvas(VisualElement view) =>
        view.SetAppThemeColor(VisualElement.BackgroundColorProperty, Color.FromArgb("#F5F5F5"), Color.FromArgb("#202020"));

    internal static void ShadeRow(VisualElement view, bool alternate, bool selected = false) =>
        view.SetAppThemeColor(VisualElement.BackgroundColorProperty,
            selected ? LightSelected : alternate ? Color.FromArgb("#F8F9FB") : Colors.Transparent,
            selected ? DarkSelected : alternate ? Color.FromArgb("#2D2D2D") : Colors.Transparent);

    internal static Label Text(string text = "", double size = 14, bool bold = false, bool muted = false)
    {
        var label = new Label
        {
            Text = text,
            FontSize = size,
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
            VerticalTextAlignment = TextAlignment.Center,
        };
        label.SetAppThemeColor(Label.TextColorProperty, muted ? LightMuted : LightText, muted ? DarkMuted : DarkText);
        return label;
    }

    internal static Button Action(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            CornerRadius = 6,
            Padding = new Thickness(11, 6),
            MinimumHeightRequest = 34,
            HorizontalOptions = LayoutOptions.Start,
        };
        if (primary)
        {
            button.BackgroundColor = Color.FromArgb("#0F6CBD");
            button.TextColor = Colors.White;
        }
        else
        {
            button.BorderWidth = 1;
            button.SetAppThemeColor(Button.BorderColorProperty, LightStroke, DarkStroke);
            button.SetAppThemeColor(Button.TextColorProperty, LightText, DarkText);
            Surface(button);
        }

        return button;
    }

    internal static Button OverlayAction(string automationId) => new()
    {
        AutomationId = automationId,
        BackgroundColor = Colors.Transparent,
        BorderWidth = 0,
        Padding = 0,
        HorizontalOptions = LayoutOptions.Fill,
        VerticalOptions = LayoutOptions.Fill,
    };

    internal static Border Card(View content, Thickness padding = default)
    {
        var border = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
            Padding = padding,
            Content = content,
        };
        border.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(LightStroke), new SolidColorBrush(DarkStroke));
        Surface(border);
        return border;
    }

    internal static void Select(Button button, bool selected)
    {
        button.SetAppThemeColor(Button.BackgroundColorProperty,
            selected ? LightSelected : LightSurface,
            selected ? DarkSelected : DarkSurface);
    }

    internal static BoxView Divider()
    {
        var line = new BoxView { HeightRequest = 1 };
        line.SetAppThemeColor(BoxView.ColorProperty, LightStroke, DarkStroke);
        return line;
    }
}
