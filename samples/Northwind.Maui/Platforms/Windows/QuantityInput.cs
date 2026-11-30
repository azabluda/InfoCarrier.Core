// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.Maui.Handlers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Northwind.Maui;

internal sealed class QuantityInput(int initialValue) : View
{
    internal int InitialValue { get; } = initialValue;
    internal event Action<string>? TextEdited;

    internal void OnTextEdited(string text) => TextEdited?.Invoke(text);
}

internal sealed class QuantityInputHandler() : ViewHandler<QuantityInput, NumberBox>(ViewMapper)
{
    private TextBox? _input;

    protected override NumberBox CreatePlatformView() => new()
    {
        Value = VirtualView.InitialValue,
        Minimum = 0,
        Maximum = int.MaxValue,
        SmallChange = 1,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
        ValidationMode = NumberBoxValidationMode.Disabled,
    };

    protected override void ConnectHandler(NumberBox platformView)
    {
        base.ConnectHandler(platformView);
        platformView.Loaded += OnLoaded;
    }

    protected override void DisconnectHandler(NumberBox platformView)
    {
        platformView.Loaded -= OnLoaded;
        if (_input is not null)
        {
            _input.TextChanging -= OnTextChanging;
            _input = null;
        }

        base.DisconnectHandler(platformView);
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_input is not null)
        {
            _input.TextChanging -= OnTextChanging;
        }

        // NumberBox.ValueChanged waits for Enter, stepping, or focus loss.
        _input = FindInput(PlatformView);
        if (_input is not null)
        {
            _input.TextChanging += OnTextChanging;
        }
    }

    private static TextBox? FindInput(DependencyObject element)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(element, i);
            if ((child as TextBox ?? FindInput(child)) is { } input)
            {
                return input;
            }
        }

        return null;
    }

    private void OnTextChanging(TextBox sender, TextBoxTextChangingEventArgs args) =>
        VirtualView.OnTextEdited(sender.Text);
}
