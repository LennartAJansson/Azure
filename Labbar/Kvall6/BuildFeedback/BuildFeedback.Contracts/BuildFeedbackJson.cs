using System.Text.Json;

namespace BuildFeedback.Contracts;

/// <summary>Gemensamma JSON-inställningar så att avsändare och mottagare alltid är överens.</summary>
public static class BuildFeedbackJson
{
  public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
