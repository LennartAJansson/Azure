using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.SignalRService;
using Microsoft.Extensions.Logging;

namespace TelemetryFunctions;

/// <summary>
/// Läser från topicen "telemetry" (subscription "consumer"), skriver idempotent till Azure SQL
/// och skickar värdet vidare till alla anslutna webbläsare via SignalR Service.
///
/// Leveransen är at-least-once: samma meddelande kan komma flera gånger. Därför är databasskrivningen
/// idempotent (unikt index på DeviceId + Seq). SignalR-sändningen sker även för en dubblett - det är
/// ofarligt eftersom klienten slår ihop på (deviceId, seq), och det gör att ett omförsök efter ett
/// misslyckat steg aldrig tappar realtidsuppdateringen.
/// Kastar funktionen ett undantag försöker Service Bus igen, och efter maxDeliveryCount hamnar meddelandet i dead-letter.
/// </summary>
public sealed partial class TelemetryConsumerFunction(TelemetryStore store, ILogger<TelemetryConsumerFunction> logger)
{
    [Function("telemetry-consumer")]
    [SignalROutput(HubName = "telemetry", ConnectionStringSetting = "AzureSignalRConnectionString")]
    public async Task<SignalRMessageAction?> Run(
        [ServiceBusTrigger("%TelemetryTopic%", "consumer", Connection = "ServiceBusConnection")] string body,
        CancellationToken ct)
    {
        TelemetryMessage? m;
        try
        {
            m = JsonSerializer.Deserialize<TelemetryMessage>(body, TelemetryMessage.Json);
        }
        catch (JsonException)
        {
            m = null;
        }

        // Ett meddelande som aldrig går att tolka ska inte försöka om och om igen.
        // Ingest validerar redan, så det här är ett "kan inte hända"-fall: logga och släpp det.
        if (m is null || string.IsNullOrEmpty(m.DeviceId) || m.Seq < 1)
        {
            LogUnreadable();
            return null;
        }

        var inserted = await store.InsertIfNewAsync(m, ct);
        if (inserted) LogStored(m.DeviceId, m.Seq);
        else LogDuplicate(m.DeviceId, m.Seq);

        // Klientens metod heter "reading". Ett argument: själva mätvärdet.
        // En Dictionary i stället för TelemetryMessage: SignalR-bindningen serialiserar själv, och en
        // klass kan då få PascalCase-fält (Seq, DeviceId) i stället för kontraktets camelCase (seq, deviceId).
        return new SignalRMessageAction("reading")
        {
            Arguments =
            [
                new Dictionary<string, object>
                {
                    ["deviceId"] = m.DeviceId,
                    ["seq"] = m.Seq,
                    ["measuredAt"] = m.MeasuredAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
                    ["receivedAt"] = m.ReceivedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"),
                    ["temperatureC"] = m.TemperatureC,
                    ["pressureHpa"] = m.PressureHpa,
                    ["humidityPct"] = m.HumidityPct,
                },
            ],
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Consumer: sparade {DeviceId} seq {Seq}")]
    private partial void LogStored(string deviceId, long seq);

    [LoggerMessage(Level = LogLevel.Information, Message = "Consumer: dubblett ignorerad {DeviceId} seq {Seq}")]
    private partial void LogDuplicate(string deviceId, long seq);

    [LoggerMessage(Level = LogLevel.Error, Message = "Consumer: meddelandet gick inte att tolka och släpps")]
    private partial void LogUnreadable();
}
