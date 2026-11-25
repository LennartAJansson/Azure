namespace Flasher.Application.Servicebus;

using System.Text.Json;

using Azure.Messaging.ServiceBus;

using BuildNotifier.Contracts;

using Flasher.Domain.Abstract;

internal class Worker(ILogger<Worker> logger, IFlasherService service)
  : BackgroundService
{
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    string connectionString = "Endpoint=sb://azuredevopsnotification.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=8WMFfZdYraet8TBUAti2VHbzXV2zArU63+ASbEHlZFw=";
    string queueName = "builds";
    await using ServiceBusClient client = new(connectionString);
    ServiceBusReceiverOptions options = new()
    {
      PrefetchCount = 1,
      ReceiveMode = ServiceBusReceiveMode.ReceiveAndDelete
    };
    ServiceBusReceiver receiver = client.CreateReceiver(queueName, options);
    while (!stoppingToken.IsCancellationRequested)
    {
      ServiceBusReceivedMessage receivedMessage = await receiver.ReceiveMessageAsync(cancellationToken: stoppingToken);


      if (receivedMessage is not null)
      {
        string body = receivedMessage.Body.ToString();
        FlasherNotification notification = JsonSerializer.Deserialize<FlasherNotification>(body);

        if (notification.Result != "succeeded")
          await service.FlashOn();
        else
          await service.FlashOff();

        //Connect API to get responsible committer
        //SignalR

        logger.LogInformation("Worker running at: {time}", DateTimeOffset.Now);
        logger.LogInformation("Message: {message}", notification);
      }

      await Task.Delay(1000, stoppingToken);
    }
  }
}
