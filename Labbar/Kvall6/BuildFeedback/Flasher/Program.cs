using Azure.Messaging.ServiceBus;

using Flasher;

using Microsoft.Extensions.Options;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

// Type=notify i systemd, så att systemctl vet när tjänsten faktiskt är igång.
builder.Services.AddSystemd();

builder.Services.AddOptions<ServiceBusOptions>()
  .BindConfiguration(ServiceBusOptions.SectionName)
  .ValidateDataAnnotations()
  .ValidateOnStart();

builder.Services.AddOptions<FlasherOptions>()
  .BindConfiguration(FlasherOptions.SectionName)
  .ValidateDataAnnotations()
  .ValidateOnStart();

// Containern kastar bort (Dispose) klienten och GPIO-tjänsten vid nedstängning.
builder.Services.AddSingleton(sp =>
{
  ServiceBusOptions sb = sp.GetRequiredService<IOptions<ServiceBusOptions>>().Value;
  ServiceBusClientOptions clientOptions = new()
  {
    TransportType = sb.UseWebSockets ? ServiceBusTransportType.AmqpWebSockets : ServiceBusTransportType.AmqpTcp,
  };

  return new ServiceBusClient(sb.ConnectionString, clientOptions);
});

if (OperatingSystem.IsLinux())
{
  builder.Services.AddSingleton<IFlasherService, GpioFlasherService>();
}
else
{
  builder.Services.AddSingleton<IFlasherService, LoggingFlasherService>();
}

builder.Services.AddHostedService<BuildFeedbackWorker>();

await builder.Build().RunAsync();
