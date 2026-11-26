using Microsoft.Data.SqlClient;

namespace TelemetryFunctions;

/// <summary>
/// Skriver mätvärden till Azure SQL idempotent. Det unika indexet (DeviceId, Seq) är
/// det som garanterar att en dubblett aldrig blir två rader - även om två instanser
/// försöker samtidigt. Koden nedan är bara artigheten att slippa kasta fel i det vanliga fallet.
/// </summary>
public sealed class TelemetryStore
{
    private const string InsertSql = """
        INSERT INTO dbo.Telemetry (DeviceId, Seq, MeasuredAt, ReceivedAt, TemperatureC, PressureHpa, HumidityPct)
        SELECT @DeviceId, @Seq, @MeasuredAt, @ReceivedAt, @TemperatureC, @PressureHpa, @HumidityPct
        WHERE NOT EXISTS (SELECT 1 FROM dbo.Telemetry WITH (UPDLOCK, HOLDLOCK)
                          WHERE DeviceId = @DeviceId AND Seq = @Seq);
        """;

    private readonly string _connectionString;

    public TelemetryStore()
    {
        _connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__TelemetryDb")
            ?? throw new InvalidOperationException("App Setting 'ConnectionStrings__TelemetryDb' saknas.");
    }

    /// <returns>true om raden var ny, false om den redan fanns (dubblett).</returns>
    public async Task<bool> InsertIfNewAsync(TelemetryMessage m, CancellationToken ct)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);

        await using var cmd = new SqlCommand(InsertSql, connection);
        cmd.Parameters.AddWithValue("@DeviceId", m.DeviceId);
        cmd.Parameters.AddWithValue("@Seq", m.Seq);
        cmd.Parameters.AddWithValue("@MeasuredAt", m.MeasuredAt.UtcDateTime);
        cmd.Parameters.AddWithValue("@ReceivedAt", m.ReceivedAt.UtcDateTime);
        cmd.Parameters.AddWithValue("@TemperatureC", m.TemperatureC);
        cmd.Parameters.AddWithValue("@PressureHpa", m.PressureHpa);
        cmd.Parameters.AddWithValue("@HumidityPct", m.HumidityPct);

        try
        {
            return await cmd.ExecuteNonQueryAsync(ct) == 1;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            // Någon hann före mellan kontrollen och insättningen. Det unika indexet höll - alltså en dubblett.
            return false;
        }
    }
}
