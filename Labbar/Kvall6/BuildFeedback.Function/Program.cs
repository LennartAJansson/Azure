using Azure.Messaging.ServiceBus;

using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

FunctionsApplicationBuilder builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

// Gör ingenting förrän APPLICATIONINSIGHTS_CONNECTION_STRING finns (kväll 8).
builder.Services
  .AddApplicationInsightsTelemetryWorkerService()
  .ConfigureFunctionsApplicationInsights();

// En klient för hela appen. Anslutningssträngen (Send-policyn på topicen) kommer från App Settings.
builder.Services.AddSingleton(serviceProvider =>
  new ServiceBusClient(
    serviceProvider.GetRequiredService<IConfiguration>()["ServiceBusConnection"]
      ?? throw new InvalidOperationException("App Setting ServiceBusConnection saknas.")));

builder.Build().Run();
