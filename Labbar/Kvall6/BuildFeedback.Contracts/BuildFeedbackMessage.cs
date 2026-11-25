namespace BuildFeedback.Contracts;

/// <summary>
/// Meddelandet som Function skickar till Service Bus och som Flasher läser.
/// Bara det som lampan och en eventuell logg behöver, inte hela Azure DevOps-payloaden.
/// </summary>
public sealed record BuildFeedbackMessage(
  string BuildNumber,
  string Status,
  string Result,
  DateTimeOffset? FinishTime,
  string? SourceBranch,
  string? RepositoryName,
  string? BuildUrl);
