using System.Text.Json;

using Azure.Messaging.ServiceBus;

using BuildFeedback.Contracts;

using Microsoft.Extensions.Options;

namespace Flasher;

/// <summary>
/// Lyssnar på Service Bus och slår på utgången när ett bygge har misslyckats och av när det lyckas.
/// Övriga resultat (till exempel avbrutet bygge) lämnar utgången som den är.
/// </summary>
internal sealed partial class BuildFeedbackWorker(
  ServiceBusClient client,
  IOptions<ServiceBusOptions> options,
  IFlasherService flasher,
  ILogger<BuildFeedbackWorker> logger) : BackgroundService
{
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    ServiceBusOptions sb = options.Value;
    ServiceBusProcessorOptions processorOptions = new()
    {
      MaxConcurrentCalls = 1, // ett meddelande i taget, så ordningen bevaras
      ReceiveMode = ServiceBusReceiveMode.PeekLock,
    };

    await using ServiceBusProcessor processor = string.IsNullOrWhiteSpace(sb.Queue)
      ? client.CreateProcessor(sb.Topic, sb.Subscription, processorOptions)
      : client.CreateProcessor(sb.Queue, processorOptions);

    processor.ProcessMessageAsync += HandleMessageAsync;
    processor.ProcessErrorAsync += HandleErrorAsync;

    await processor.StartProcessingAsync(stoppingToken);
    LogListening(logger, processor.EntityPath);

    try
    {
      await Task.Delay(Timeout.Infinite, stoppingToken);
    }
    catch (OperationCanceledException)
    {
      // Normal nedstängning.
    }

    await processor.StopProcessingAsync(CancellationToken.None);
  }

  private async Task HandleMessageAsync(ProcessMessageEventArgs args)
  {
    BuildFeedbackMessage? build;
    try
    {
      build = args.Message.Body.ToObjectFromJson<BuildFeedbackMessage>(BuildFeedbackJson.Options);
    }
    catch (JsonException ex)
    {
      await args.DeadLetterMessageAsync(args.Message, "InvalidPayload", ex.Message, args.CancellationToken);
      return;
    }

    if (build is null)
    {
      await args.DeadLetterMessageAsync(args.Message, "EmptyPayload", cancellationToken: args.CancellationToken);
      return;
    }

    switch (build.Result)
    {
      case BuildResults.Failed:
        flasher.TurnOn();
        break;
      case BuildResults.Succeeded:
        flasher.TurnOff();
        break;
      default:
        LogNoChange(logger, build.BuildNumber, build.Result);
        break;
    }

    LogHandled(logger, build.BuildNumber, build.Result);

    // Med AutoCompleteMessages (standard) kvitteras meddelandet när metoden returnerar utan fel.
    // Kastas ett undantag släpps låset och Service Bus försöker igen, tills MaxDeliveryCount och dead-letter.
  }

  private Task HandleErrorAsync(ProcessErrorEventArgs args)
  {
    LogServiceBusError(logger, args.Exception, args.ErrorSource, args.EntityPath);
    return Task.CompletedTask;
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Lyssnar på {EntityPath}.")]
  private static partial void LogListening(ILogger logger, string entityPath);

  [LoggerMessage(Level = LogLevel.Information, Message = "Hanterade bygge {BuildNumber}: {Result}.")]
  private static partial void LogHandled(ILogger logger, string buildNumber, string result);

  [LoggerMessage(Level = LogLevel.Information, Message = "Bygge {BuildNumber} har resultatet {Result}, utgången lämnas oförändrad.")]
  private static partial void LogNoChange(ILogger logger, string buildNumber, string result);

  [LoggerMessage(Level = LogLevel.Error, Message = "Fel i Service Bus ({ErrorSource}) på {EntityPath}.")]
  private static partial void LogServiceBusError(ILogger logger, Exception exception, ServiceBusErrorSource errorSource, string entityPath);
}
