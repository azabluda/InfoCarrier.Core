// Licensed under the MIT license. See license.txt file in the project root for license information.

namespace Northwind.Maui.WinUI;

public partial class App : MauiWinUIApplication
{
    public App() => InitializeComponent();

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
