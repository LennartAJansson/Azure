using System.Text;
using Azure.Messaging.ServiceBus;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace TelemetryFunctions;

/// <summary>
/// POST /api/ingest - tar emot ett mätvärde, validerar och lägger det på topicen "telemetry".
/// Funktionen skriver INTE till databasen. Den svarar 202 när Service Bus har tagit emot meddelandet.
/// Svarskoder och regler: se KONTRAKT.md.
/// </summary>
public sealed partial class IngestFunction(
    ServiceBusClient serviceBus,
    DeviceKeyValidator keys,
    ILogger<IngestFunction> logger)
{
    [Function("ingest")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "ingest")] HttpRequest req,
        CancellationToken ct)
    {
        if (!keys.HasKeys)
        {
            LogNoKeys();
            return new ObjectResult(new { error = "Servern saknar konfigurerade enhetsnycklar." }) { StatusCode = 500 };
        }

        if (!keys.IsValid(req.Headers["x-device-key"].FirstOrDefault()))
            return new UnauthorizedObjectResult(new { error = "Ogiltig eller saknad x-device-key." });

        if (req.ContentLength is > TelemetryValidator.MaxBodyBytes)
            return new ObjectResult(new { error = "Bodyn är för stor." }) { StatusCode = StatusCodes.Status413PayloadTooLarge };

        var body = await ReadBodyAsync(req, ct);
        if (body is null)
            return new ObjectResult(new { error = "Bodyn är för stor." }) { StatusCode = StatusCodes.Status413PayloadTooLarge };

        var result = TelemetryValidator.Validate(body, DateTimeOffset.UtcNow);
        switch (result.Outcome)
        {
            case TelemetryValidator.Outcome.BadRequest:
                LogRejected(result.Error!);
                return new BadRequestObjectResult(new { error = result.Error });
            case TelemetryValidator.Outcome.Unprocessable:
                LogRejected(result.Error!);
                return new UnprocessableEntityObjectResult(new { error = result.Error });
        }

        var m = result.Message!;
        var message = new ServiceBusMessage(BinaryData.FromObjectAsJson(m, TelemetryMessage.Json))
        {
            // Samma nyckel som i databasen. Duplicate detection på topicen släpper bara igenom
            // första meddelandet med ett givet MessageId inom tidsfönstret.
            MessageId = $"{m.DeviceId}:{m.Seq}",
            ContentType = "application/json",
            Subject = "telemetry",
        };
        message.ApplicationProperties["deviceId"] = m.DeviceId;
        message.ApplicationProperties["seq"] = m.Seq;

        var topic = Environment.GetEnvironmentVariable("TelemetryTopic") ?? "telemetry";
        await using var sender = serviceBus.CreateSender(topic);
        try
        {
            await sender.SendMessageAsync(message, ct);
        }
        catch (ServiceBusException ex) when (ex.IsTransient)
        {
            LogTransient(ex);
            return new ObjectResult(new { error = "Service Bus är tillfälligt otillgängligt, försök igen." })
            { StatusCode = StatusCodes.Status503ServiceUnavailable };
        }

        LogAccepted(m.DeviceId, m.Seq);
        return new AcceptedResult();
    }

    /// <summary>Läser bodyn men högst MaxBodyBytes (ContentLength kan saknas vid chunked).</summary>
    private static async Task<string?> ReadBodyAsync(HttpRequest req, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[512];
        int read;
        while ((read = await req.Body.ReadAsync(buffer, ct)) > 0)
        {
            ms.Write(buffer, 0, read);
            if (ms.Length > TelemetryValidator.MaxBodyBytes) return null;
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Ingest: tog emot {DeviceId} seq {Seq}")]
    private partial void LogAccepted(string deviceId, long seq);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ingest: avvisade mätvärde: {Reason}")]
    private partial void LogRejected(string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ingest: Service Bus tillfälligt fel")]
    private partial void LogTransient(Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "Ingest: App Setting 'DeviceKeys' saknas eller är tom")]
    private partial void LogNoKeys();
}
