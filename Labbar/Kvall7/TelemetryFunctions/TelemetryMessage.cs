using System.Text.Json;
using System.Text.Json.Serialization;

namespace TelemetryFunctions;

/// <summary>
/// Kontraktet för ett mätvärde (se KONTRAKT.md). Samma form används från sensorn,
/// på topicen och mot Angular - plus receivedAt som ingest lägger till.
/// </summary>
public sealed record TelemetryMessage
{
    public int SchemaVersion { get; init; } = 1;
    public string DeviceId { get; init; } = "";
    public long Seq { get; init; }
    public DateTimeOffset MeasuredAt { get; init; }
    public DateTimeOffset ReceivedAt { get; init; }
    public double TemperatureC { get; init; }
    public double PressureHpa { get; init; }
    public double HumidityPct { get; init; }

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.Strict,
    };
}
