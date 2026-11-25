using System.Text.Json;

using Azure.Messaging.ServiceBus;

using BuildFeedback.Contracts;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace BuildFeedback.Functions;

/// <summary>
/// Tar emot Azure DevOps Service Hook (build.complete) och lägger ett litet meddelande på Service Bus.
/// Köns eller topicens namn och anslutningen hämtas från App Settings.
/// </summary>
public sealed partial class BuildEventFunction(ILogger<BuildEventFunction> logger)
{
  [Function("BuildEvent")]
  public async Task<BuildEventResult> RunAsync(
    [HttpTrigger(AuthorizationLevel.Function, "post", Route = "build-events")] HttpRequest request,
    CancellationToken cancellationToken)
  {
    DevOpsBuildEvent? buildEvent;
    try
    {
      buildEvent = await request.ReadFromJsonAsync<DevOpsBuildEvent>(BuildFeedbackJson.Options, cancellationToken);
    }
    catch (JsonException ex)
    {
      LogInvalidJson(logger, ex);
      return BuildEventResult.Reject("Ogiltig JSON.");
    }

    if (buildEvent?.Resource is not { BuildNumber: { Length: > 0 } buildNumber, Result: { Length: > 0 } result } resource)
    {
      LogMissingFields(logger);
      return BuildEventResult.Reject("Payloaden saknar resource.buildNumber eller resource.result.");
    }

    // Service Hooks kan skicka andra händelser (till exempel testmeddelanden). De kvitteras men skickas inte vidare.
    if (!string.Equals(buildEvent.EventType, "build.complete", StringComparison.OrdinalIgnoreCase))
    {
      LogIgnored(logger, buildEvent.EventType);
      return BuildEventResult.Ignore();
    }

    BuildFeedbackMessage payload = new(
      buildNumber,
      resource.Status ?? "completed",
      result,
      resource.FinishTime,
      resource.SourceBranch,
      resource.Repository?.Name,
      resource.Links?.Web?.Href);

    // Samma event-id vid omleverans från Azure DevOps ger samma MessageId, så duplicate detection (kväll 5) tar bort dubbletter.
    ServiceBusMessage message = new(BinaryData.FromObjectAsJson(payload, BuildFeedbackJson.Options))
    {
      MessageId = buildEvent.Id ?? $"{buildNumber}-{result}",
      ContentType = "application/json",
      Subject = result,
    };

    // Går att filtrera på i subscriptions: result = 'failed'
    message.ApplicationProperties["result"] = result;

    LogPublished(logger, buildNumber, result);
    return BuildEventResult.Publish(message);
  }

  [LoggerMessage(Level = LogLevel.Warning, Message = "Kunde inte läsa request-body som JSON.")]
  private static partial void LogInvalidJson(ILogger logger, Exception exception);

  [LoggerMessage(Level = LogLevel.Warning, Message = "Payloaden saknar nödvändiga fält.")]
  private static partial void LogMissingFields(ILogger logger);

  [LoggerMessage(Level = LogLevel.Information, Message = "Ignorerar händelse av typen {EventType}.")]
  private static partial void LogIgnored(ILogger logger, string? eventType);

  [LoggerMessage(Level = LogLevel.Information, Message = "Publicerar bygge {BuildNumber} med resultat {Result}.")]
  private static partial void LogPublished(ILogger logger, string buildNumber, string result);
}

/// <summary>HTTP-svaret plus ett valfritt Service Bus-meddelande. Är <see cref="Message"/> null skickas inget.</summary>
public sealed class BuildEventResult
{
  [HttpResult]
  public IActionResult Http { get; init; } = new OkResult();

  [ServiceBusOutput("%BuildFeedbackDestination%", Connection = "ServiceBusConnection")]
  public ServiceBusMessage? Message { get; init; }

  internal static BuildEventResult Publish(ServiceBusMessage message) => new() { Http = new OkResult(), Message = message };

  internal static BuildEventResult Ignore() => new() { Http = new OkResult() };

  internal static BuildEventResult Reject(string detail) =>
    new() { Http = new BadRequestObjectResult(new ProblemDetails { Title = "Ogiltig förfrågan", Detail = detail, Status = StatusCodes.Status400BadRequest }) };
}
