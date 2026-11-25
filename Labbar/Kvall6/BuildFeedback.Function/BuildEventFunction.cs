using System.Text.Json;

using Azure.Messaging.ServiceBus;

using BuildFeedback.Contracts;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BuildFeedback.Functions;

/// <summary>
/// Tar emot Azure DevOps Service Hook (build.complete) och lägger ett litet meddelande på Service Bus.
/// Topicens namn (BuildFeedbackDestination) och anslutningen (ServiceBusConnection) hämtas från App Settings.
/// </summary>
/// <remarks>
/// Vi skickar med en ServiceBusSender i stället för en output binding. I labbmiljön serialiserades ett
/// ServiceBusMessage från output binding som JSON in i meddelandets kropp, så Subject och application properties
/// hamnade inuti kroppen och Service Bus filter kunde inte se dem.
/// </remarks>
public sealed partial class BuildEventFunction(
  ServiceBusClient client,
  IConfiguration configuration,
  ILogger<BuildEventFunction> logger)
{
  [Function("BuildEvent")]
  public async Task<IActionResult> RunAsync(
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
      return Reject("Ogiltig JSON.");
    }

    if (buildEvent?.Resource is not { BuildNumber: { Length: > 0 } buildNumber } resource ||
        ResolveResult(resource) is not { Length: > 0 } result)
    {
      LogMissingFields(logger);
      return Reject("Payloaden saknar resource.buildNumber eller resource.result.");
    }

    // Service Hooks kan skicka andra händelser (till exempel testmeddelanden). De kvitteras men skickas inte vidare.
    if (!string.Equals(buildEvent.EventType, "build.complete", StringComparison.OrdinalIgnoreCase))
    {
      LogIgnored(logger, buildEvent.EventType);
      return new OkResult();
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

    string destination = configuration["BuildFeedbackDestination"]
      ?? throw new InvalidOperationException("App Setting BuildFeedbackDestination saknas.");

    await using ServiceBusSender sender = client.CreateSender(destination);
    await sender.SendMessageAsync(message, cancellationToken);

    LogPublished(logger, buildNumber, result);
    return new OkResult();
  }

  private static BadRequestObjectResult Reject(string detail) =>
    new(new ProblemDetails { Title = "Ogiltig förfrågan", Detail = detail, Status = StatusCodes.Status400BadRequest });

  // Riktiga byggen har status "completed" och result "succeeded" eller "failed". Service Hooks testknapp och resource
  // version 1.0 skickar ett äldre format där resultatet ligger i status och result saknas, så vi faller tillbaka på status.
  private static string? ResolveResult(DevOpsBuildResource resource)
  {
    if (!string.IsNullOrEmpty(resource.Result))
    {
      return resource.Result;
    }

    string? status = resource.Status;
    bool statusIsResult = status is BuildResults.Succeeded or BuildResults.PartiallySucceeded or BuildResults.Failed or BuildResults.Canceled;
    return statusIsResult ? status : null;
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
