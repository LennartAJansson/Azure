using System.Text.Json.Serialization;

namespace BuildFeedback.Functions;

// Bara de fält vi använder av Azure DevOps "build.complete". Resten ignoreras vid deserialisering.
// Exempel på hela payloaden finns i samples/BuildSample.json.

internal sealed record DevOpsBuildEvent(
  string? Id,
  string? EventType,
  DevOpsBuildResource? Resource);

internal sealed record DevOpsBuildResource(
  string? BuildNumber,
  string? Status,
  string? Result,
  DateTimeOffset? FinishTime,
  string? SourceBranch,
  DevOpsRepository? Repository,
  [property: JsonPropertyName("_links")] DevOpsLinks? Links);

internal sealed record DevOpsRepository(string? Name);

internal sealed record DevOpsLinks(DevOpsLink? Web);

internal sealed record DevOpsLink(string? Href);
