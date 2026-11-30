// Licensed under the MIT license. See license.txt file in the project root for license information.

using Northwind.Client;

namespace Northwind.Maui;

internal static class MauiProgram
{
    internal static MauiApp CreateMauiApp()
    {
        MauiAppBuilder builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<NorthwindApp>();
        builder.ConfigureMauiHandlers(handlers => handlers.AddHandler<QuantityInput, QuantityInputHandler>());
        string server = Environment.GetEnvironmentVariable("NORTHWIND_SERVER_URL") ?? "http://localhost:5199";
        builder.Services.AddSingleton(_ => new HttpClient
        {
            BaseAddress = new Uri(server.TrimEnd('/') + "/", UriKind.Absolute),
            Timeout = TimeSpan.FromSeconds(15),
        });
        builder.Services.AddNorthwindSampleClient();
        return builder.Build();
    }
}
