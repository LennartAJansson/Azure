using Azure.Messaging.ServiceBus;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TelemetryFunctions;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

// En ServiceBusClient för hela processen (den äger anslutningen). Senders skapas per anrop.
builder.Services.AddSingleton(_ =>
{
    // Två nycklar med minsta möjliga behörighet: ingest får bara SKICKA (policy "send"),
    // consumer-triggern får bara LYSSNA (policy "listen", App Setting "ServiceBusConnection").
    var connection = Environment.GetEnvironmentVariable("ServiceBusSendConnection")
        ?? throw new InvalidOperationException("App Setting 'ServiceBusSendConnection' saknas.");
    return new ServiceBusClient(connection);
});

builder.Services.AddSingleton<TelemetryStore>();
builder.Services.AddSingleton<DeviceKeyValidator>();

builder.Build().Run();
