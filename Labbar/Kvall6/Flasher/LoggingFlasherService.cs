namespace Flasher;

/// <summary>Används på utvecklingsdatorn (Windows/macOS) där det inte finns någon GPIO.</summary>
internal sealed partial class LoggingFlasherService(ILogger<LoggingFlasherService> logger) : IFlasherService
{
  public void TurnOn() => LogState(logger, "PÅ");

  public void TurnOff() => LogState(logger, "AV");

  [LoggerMessage(Level = LogLevel.Information, Message = "Utgång: {State} (ingen GPIO på den här datorn)")]
  private static partial void LogState(ILogger logger, string state);
}
