namespace BuildFeedback.Contracts;

/// <summary>Värden för <c>resource.result</c> i Azure DevOps build.complete.</summary>
public static class BuildResults
{
  public const string Succeeded = "succeeded";
  public const string PartiallySucceeded = "partiallySucceeded";
  public const string Failed = "failed";
  public const string Canceled = "canceled";
}
