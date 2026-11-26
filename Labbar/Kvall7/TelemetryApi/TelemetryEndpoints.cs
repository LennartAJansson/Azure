namespace TelemetryApi;

public static class TelemetryEndpoints
{
    private const int DefaultLimit = 5000;
    private const int MaxLimit = 20000;

    public static void MapTelemetryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/telemetry").WithTags("Telemetry");

        // GET /api/telemetry?from=...&to=...&deviceId=...&limit=...
        // Standard: senaste 24 timmarna. Svaret är sorterat äldst först, redo att ritas.
        group.MapGet("/", async (
            DateTimeOffset? from,
            DateTimeOffset? to,
            string? deviceId,
            int? limit,
            TelemetryRepository repo,
            CancellationToken ct) =>
        {
            var end = to ?? DateTimeOffset.UtcNow;
            var start = from ?? end.AddHours(-24);
            if (start > end) return Results.BadRequest(new { error = "from måste vara före to." });

            var take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
            return Results.Ok(await repo.GetRangeAsync(start, end, deviceId, take, ct));
        })
        .WithName("GetTelemetry");

        // GET /api/telemetry/latest?deviceId=...  - senaste värdet per enhet.
        group.MapGet("/latest", async (string? deviceId, TelemetryRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.GetLatestAsync(deviceId, ct)))
        .WithName("GetLatestTelemetry");
    }
}
