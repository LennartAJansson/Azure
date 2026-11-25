namespace BuildNotifier.Contracts;

public record FlasherNotification(string BuildId,
  string ApiUrl,
  string Status,
  string Result,
  DateTime FinishTime,
  string SourceBranch,
  string SourceVersion,
  string RepositoryId,
  string RepositoryName);
