using Microsoft.Data.SqlClient;

namespace TelemetryApi;

public sealed record Reading(
    string DeviceId,
    long Seq,
    DateTimeOffset MeasuredAt,
    DateTimeOffset ReceivedAt,
    double TemperatureC,
    double PressureHpa,
    double HumidityPct);

/// <summary>Läsning av mätvärden. API:t skriver aldrig - det gör bara consumer-funktionen.</summary>
public sealed class TelemetryRepository
{
    private readonly string _connectionString;

    public TelemetryRepository(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("TelemetryDb")
            ?? throw new InvalidOperationException("ConnectionStrings:TelemetryDb saknas.");
    }

    /// <summary>Senaste <paramref name="limit"/> raderna i intervallet, men returnerade i tidsordning (äldst först).</summary>
    public async Task<List<Reading>> GetRangeAsync(
        DateTimeOffset from, DateTimeOffset to, string? deviceId, int limit, CancellationToken ct)
    {
        const string sql = """
            SELECT * FROM (
                SELECT TOP (@Limit) DeviceId, Seq, MeasuredAt, ReceivedAt, TemperatureC, PressureHpa, HumidityPct
                FROM dbo.Telemetry
                WHERE MeasuredAt >= @From AND MeasuredAt <= @To
                  AND (@DeviceId IS NULL OR DeviceId = @DeviceId)
                ORDER BY MeasuredAt DESC, Seq DESC
            ) newest
            ORDER BY MeasuredAt, Seq;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@Limit", limit);
        cmd.Parameters.AddWithValue("@From", from.UtcDateTime);
        cmd.Parameters.AddWithValue("@To", to.UtcDateTime);
        cmd.Parameters.AddWithValue("@DeviceId", (object?)deviceId ?? DBNull.Value);

        return await ReadAsync(cmd, ct);
    }

    public async Task<List<Reading>> GetLatestAsync(string? deviceId, CancellationToken ct)
    {
        // Senaste värdet per enhet (eller för en enda enhet).
        const string sql = """
            SELECT DeviceId, Seq, MeasuredAt, ReceivedAt, TemperatureC, PressureHpa, HumidityPct
            FROM (
                SELECT *, ROW_NUMBER() OVER (PARTITION BY DeviceId ORDER BY MeasuredAt DESC, Seq DESC) AS rn
                FROM dbo.Telemetry
                WHERE @DeviceId IS NULL OR DeviceId = @DeviceId
            ) t
            WHERE rn = 1
            ORDER BY DeviceId;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@DeviceId", (object?)deviceId ?? DBNull.Value);
        return await ReadAsync(cmd, ct);
    }

    private static async Task<List<Reading>> ReadAsync(SqlCommand cmd, CancellationToken ct)
    {
        var list = new List<Reading>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            list.Add(new Reading(
                r.GetString(0),
                r.GetInt64(1),
                Utc(r.GetDateTime(2)),
                Utc(r.GetDateTime(3)),
                r.GetDouble(4),
                r.GetDouble(5),
                r.GetDouble(6)));
        }
        return list;
    }

    // datetime2 saknar tidszon; vi lagrar UTC, så märk upp det som UTC (annars serialiseras det utan "Z").
    private static DateTimeOffset Utc(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
