namespace BuildNotifier.Infrastructure.Servicebus;

using System.Text.Json;
using System.Threading.Tasks;

using Azure.Messaging.ServiceBus;

using BuildNotifier.Contracts;
using BuildNotifier.Domain.Abstract;

internal sealed class BuildNotifyService
  : IBuildNotifyService
{
  public async Task NotifyAsync(FlasherNotification message)
  {
    string connectionString = "Endpoint=sb://azuredevopsnotification.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=8WMFfZdYraet8TBUAti2VHbzXV2zArU63+ASbEHlZFw=";
    string queueName = "builds";
    string json = JsonSerializer.Serialize(message);
    await using ServiceBusClient client = new(connectionString);
    ServiceBusSender sender = client.CreateSender(queueName);
    ServiceBusMessage testMessage = new(json);
    await sender.SendMessageAsync(testMessage);
  }
}
