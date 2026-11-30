// Licensed under the MIT license. See license.txt file in the project root for license information.

using Microsoft.UI.System;
using Microsoft.UI.Windowing;
using NativeColor = Windows.UI.Color;
using NativeWindow = Microsoft.UI.Xaml.Window;

namespace Northwind.Maui.WinUI;

internal static class WindowAppearance
{
    internal static void Attach(Window window, TitleBar titleBar, Application application)
    {
        window.Created += (_, _) =>
        {
            if (window.Handler?.PlatformView is not NativeWindow native)
            {
                return;
            }

            AppWindow appWindow = native.AppWindow;
            appWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "icon.ico"));

            if (!AppWindowTitleBar.IsCustomizationSupported())
            {
                return;
            }

            AppWindowTitleBar caption = appWindow.TitleBar;
            var themeSettings = ThemeSettings.CreateForWindowId(appWindow.Id);

            void ApplyColors()
            {
                if (themeSettings.HighContrast)
                {
                    titleBar.ClearValue(VisualElement.BackgroundColorProperty);
                    titleBar.ClearValue(TitleBar.ForegroundColorProperty);
                    caption.ButtonBackgroundColor = caption.ButtonInactiveBackgroundColor = null;
                    caption.ButtonForegroundColor = caption.ButtonInactiveForegroundColor = null;
                    return;
                }

                // Match the Fluent background shared by the browser header and the navigation pane.
                bool dark = application.RequestedTheme == AppTheme.Dark;
                var (background, foreground, inactiveForeground) = dark
                    ? (Gray(41), Gray(255), Gray(173))
                    : (Gray(255), Gray(36), Gray(97));

                titleBar.BackgroundColor = Color.FromRgb(background.R, background.G, background.B);
                titleBar.ForegroundColor = Color.FromRgb(foreground.R, foreground.G, foreground.B);
                caption.ButtonBackgroundColor = caption.ButtonInactiveBackgroundColor = background;
                caption.ButtonForegroundColor = foreground;
                caption.ButtonInactiveForegroundColor = inactiveForeground;
            }

            void OnThemeChanged(object? sender, AppThemeChangedEventArgs args) => ApplyColors();
            void OnContrastChanged(ThemeSettings sender, object args) => window.Dispatcher.Dispatch(ApplyColors);
            void OnDestroying(object? sender, EventArgs args)
            {
                application.RequestedThemeChanged -= OnThemeChanged;
                themeSettings.Changed -= OnContrastChanged;
                window.Destroying -= OnDestroying;
            }

            application.RequestedThemeChanged += OnThemeChanged;
            themeSettings.Changed += OnContrastChanged;
            window.Destroying += OnDestroying;
            ApplyColors();
        };
    }

    private static NativeColor Gray(byte channel) => NativeColor.FromArgb(255, channel, channel, channel);
}
