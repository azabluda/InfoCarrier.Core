// Licensed under the MIT license. See license.txt file in the project root for license information.

using NativeWindow = Microsoft.UI.Xaml.Window;

namespace Northwind.Maui.WinUI;

internal static class WindowAppearance
{
    internal static void Attach(Window window)
    {
        window.Created += (_, _) =>
        {
            if (window.Handler?.PlatformView is NativeWindow native)
            {
                native.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "icon.ico"));
            }
        };
    }
}
