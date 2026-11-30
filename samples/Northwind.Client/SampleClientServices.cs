// Licensed under the MIT license. See license.txt file in the project root for license information.

using InfoCarrier.Core;
using Microsoft.FluentUI.AspNetCore.Components;
using Northwind.Client.Wire;
using Northwind.Shared;

namespace Northwind.Client;

internal static class SampleClientServices
{
    internal static void AddNorthwindSampleClient(this IServiceCollection services)
    {
        services.AddFluentUIComponents();
        services.AddSingleton<WireLog>();
        services.AddSingleton<IInfoCarrierSerializer, SystemTextJsonInfoCarrierSerializer>();
        services.AddSingleton<IInfoCarrierClient>(provider =>
        {
            var serializer = provider.GetRequiredService<IInfoCarrierSerializer>();
            var transport = new HttpInfoCarrierTransport(provider.GetRequiredService<HttpClient>(), serializer);
            var inspector = new InspectingTransport(transport, serializer, provider.GetRequiredService<WireLog>());
            var logger = provider.GetRequiredService<ILogger<TransportInfoCarrierClient>>();
            return InfoCarrierClient.Configure(
                new TransportInfoCarrierClient(inspector, serializer, logger),
                options => options.ConfigureShared(NorthwindDeployment.ConfigureInfoCarrier));
        });

        // Each page creates its own contexts. The order editor keeps one context to track its
        // edits, while grid requests use separate contexts and can overlap safely.
        // Explicit asynchronous navigation loads also work on single-threaded WebAssembly.
#pragma warning disable IL2026 // UseInfoCarrier resolves wire types and expressions at run time.
        services.AddDbContextFactory<NorthwindContext>(options => options.UseInfoCarrier());
#pragma warning restore IL2026
    }
}
