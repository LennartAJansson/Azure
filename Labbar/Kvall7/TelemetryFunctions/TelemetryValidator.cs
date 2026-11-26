using System.Text.Json;
using System.Text.RegularExpressions;

namespace TelemetryFunctions;

/// <summary>
/// Validering enligt KONTRAKT.md. Returnerar felmeddelanden i stället för att kasta,
/// så att ingest kan svara 400/422 med en förklaring.
/// </summary>
public static partial class TelemetryValidator
{
    public const int MaxBodyBytes = 1024;
    private static readonly TimeSpan MaxFuture = TimeSpan.FromMinutes(5);

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$")]
    private static partial Regex DeviceIdPattern();

    public enum Outcome { Ok, BadRequest, Unprocessable }

    public sealed record Result(Outcome Outcome, TelemetryMessage? Message, string? Error);

    public static Result Validate(string body, DateTimeOffset now)
    {
        JsonElement root;
        try
        {
            root = JsonDocument.Parse(body).RootElement;
        }
        catch (JsonException)
        {
            return new(Outcome.BadRequest, null, "Bodyn är inte giltig JSON.");
        }

        if (root.ValueKind != JsonValueKind.Object)
            return new(Outcome.BadRequest, null, "Bodyn måste vara ett JSON-objekt.");

        if (!TryInt(root, "schemaVersion", out var schema) || schema != 1)
            return new(Outcome.BadRequest, null, "schemaVersion måste vara 1.");

        if (!root.TryGetProperty("deviceId", out var dev) || dev.ValueKind != JsonValueKind.String
            || !DeviceIdPattern().IsMatch(dev.GetString()!))
            return new(Outcome.BadRequest, null, "deviceId saknas eller har ogiltiga tecken (A-Z a-z 0-9 . _ -, max 64).");

        if (!TryLong(root, "seq", out var seq) || seq < 1)
            return new(Outcome.BadRequest, null, "seq måste vara ett heltal >= 1.");

        // measuredAt är valfri: saknas den används mottagningstiden.
        var measuredAt = now;
        if (root.TryGetProperty("measuredAt", out var m) && m.ValueKind != JsonValueKind.Null)
        {
            if (m.ValueKind != JsonValueKind.String || !DateTimeOffset.TryParse(m.GetString(), out measuredAt))
                return new(Outcome.BadRequest, null, "measuredAt måste vara en ISO 8601-tid.");
            measuredAt = measuredAt.ToUniversalTime();
            if (measuredAt > now + MaxFuture)
                return new(Outcome.Unprocessable, null, "measuredAt ligger mer än 5 minuter fram i tiden.");
        }

        if (!TryDouble(root, "temperatureC", out var t) || !TryDouble(root, "pressureHpa", out var p)
            || !TryDouble(root, "humidityPct", out var h))
            return new(Outcome.BadRequest, null, "temperatureC, pressureHpa och humidityPct måste vara tal.");

        if (t is < -40 or > 85) return new(Outcome.Unprocessable, null, "temperatureC utanför -40..85.");
        if (p is < 300 or > 1100) return new(Outcome.Unprocessable, null, "pressureHpa utanför 300..1100.");
        if (h is < 0 or > 100) return new(Outcome.Unprocessable, null, "humidityPct utanför 0..100.");

        return new(Outcome.Ok, new TelemetryMessage
        {
            SchemaVersion = 1,
            DeviceId = dev.GetString()!,
            Seq = seq,
            MeasuredAt = measuredAt,
            ReceivedAt = now,
            TemperatureC = t,
            PressureHpa = p,
            HumidityPct = h,
        }, null);
    }

    private static bool TryInt(JsonElement e, string name, out int value)
    {
        value = 0;
        return e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out value);
    }

    private static bool TryLong(JsonElement e, string name, out long value)
    {
        value = 0;
        return e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt64(out value);
    }

    private static bool TryDouble(JsonElement e, string name, out double value)
    {
        value = 0;
        return e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number
            && p.TryGetDouble(out value) && double.IsFinite(value);
    }
}
