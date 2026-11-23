using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace MessageFunctions;

// Konsumerar från topic "demo", subscription "consumer".
// Anslutningen (SAS, Listen) ligger i App Setting "ServiceBusConnection":
//   lokalt:  local.settings.json  (emulatorn)
//   i Azure: sätts av ./04-deploy-function.ps1
public class ConsumerFunction(ILogger<ConsumerFunction> logger)
{
    [Function("consumer")]
    public void Run(
        [ServiceBusTrigger("demo", "consumer", Connection = "ServiceBusConnection")]
        ServiceBusReceivedMessage message)
    {
        // DeliveryCount visar hur många gånger meddelandet har levererats (peek-lock).
        logger.LogInformation("Mottaget {MessageId}, försök {DeliveryCount}", message.MessageId, message.DeliveryCount);

        using var doc = JsonDocument.Parse(message.Body.ToString());
        var text = doc.RootElement.GetProperty("text").GetString();

        if (string.Equals(text, "poison", StringComparison.OrdinalIgnoreCase))
        {
            // Kastas ett fel släpps låset, meddelandet levereras igen och efter
            // MaxDeliveryCount försök flyttas det till dead-letter.
            throw new InvalidOperationException($"Poison message {message.MessageId} - kan inte behandlas.");
        }

        logger.LogInformation("Klart: {Text}", text);
        // Inget fel = meddelandet slutförs automatiskt (complete).
    }
}
