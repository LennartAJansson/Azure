using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using Barometer.Visualizer.Models;
using Microsoft.AspNetCore.SignalR.Client;

namespace Barometer.Visualizer;

public enum ConnectionStatus { Connecting, Connected, Reconnecting, Error }

/// <summary>
/// Adresser och filter. Standardvärdena pekar på lokal körning (API på 5080, Function på 7071).
/// Mot Azure sätts de som miljövariabler, så koden behöver inte ändras:
///   BAROMETER_API_URL   t.ex. https://app-xxx.azurewebsites.net/api
///   BAROMETER_HUB_URL   t.ex. https://func-xxx.azurewebsites.net/api  (negotiate-endpointens bas)
///   BAROMETER_DEVICE_ID t.ex. esp32-A1B2C3D4E5F6  (deviceId står i seriemonitorn vid start)
///   BAROMETER_API_KEY   valfri, skickas som x-api-key om läs-API:t kräver det
/// Utan BAROMETER_DEVICE_ID visas alla enheter i samma graf, även simulatorn.
/// </summary>
public sealed record TelemetrySettings(string ApiBaseUrl, string HubUrl, string DeviceId, string? ApiKey, int HistoryHours)
{
    public static TelemetrySettings FromEnvironment() => new(
        Env("BAROMETER_API_URL", "http://localhost:5080/api"),
        Env("BAROMETER_HUB_URL", "http://localhost:7071/api"),
        Env("BAROMETER_DEVICE_ID", ""),
        Environment.GetEnvironmentVariable("BAROMETER_API_KEY"),
        HistoryHours: 24);

    private static string Env(string name, string fallback)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }
}

/// <summary>Reading enligt KONTRAKT.md avsnitt 4. SignalR använder samma JSON.</summary>
internal sealed record ReadingDto(
    string DeviceId,
    long Seq,
    DateTimeOffset? MeasuredAt,
    DateTimeOffset? ReceivedAt,
    double TemperatureC,
    double PressureHpa,
    double HumidityPct);

/// <summary>
/// Hämtar historik från API:t och tar emot nya värden via SignalR.
/// Live-anslutningen startas först, sedan hämtas historiken, så att inget faller mellan.
/// Det betyder att samma värde kan komma två gånger. Avdubblering och sortering sker i MainWindow.
/// </summary>
public sealed class TelemetryClient : IDisposable
{
    private const string HubMethod = "reading";
    private const int HistoryLimit = 20_000;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly TelemetrySettings _settings;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly object _gate = new();
    private HubConnection? _hub;
    private DateTimeOffset _lastSeen = DateTimeOffset.MinValue;

    public event Action<BarometerReading>? ReadingReceived;
    public event Action<ConnectionStatus, string>? StatusChanged;

    public TelemetryClient(TelemetrySettings settings)
    {
        _settings = settings;
        if (!string.IsNullOrEmpty(settings.ApiKey))
            _http.DefaultRequestHeaders.Add("x-api-key", settings.ApiKey);
    }

    public async Task RunAsync(CancellationToken ct)
    {
        _hub = new HubConnectionBuilder()
            .WithUrl(_settings.HubUrl)
            .WithAutomaticReconnect(new ForeverRetryPolicy())
            .Build();

        _hub.On<ReadingDto>(HubMethod, Publish);
        _hub.Reconnecting += _ =>
        {
            Raise(ConnectionStatus.Reconnecting, "Live-anslutningen föll, återansluter...");
            return Task.CompletedTask;
        };
        _hub.Reconnected += async _ =>
        {
            Raise(ConnectionStatus.Connected, "Återansluten, hämtar det som missades...");
            // Värden som kom medan anslutningen låg nere hämtas via historik-API:t
            await TryLoadHistoryAsync(LastSeen().AddMinutes(-1), ct);
            Raise(ConnectionStatus.Connected, "Live ansluten");
        };

        var historyLoaded = false;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                Raise(ConnectionStatus.Connecting, $"Ansluter till {_settings.HubUrl}...");
                await _hub.StartAsync(ct);
                break;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                Raise(ConnectionStatus.Error, $"Live-anslutning misslyckades: {ex.Message}. Försöker igen...");
                // Historiken går att visa även om SignalR inte är uppe än
                if (!historyLoaded)
                    historyLoaded = await TryLoadHistoryAsync(DateTimeOffset.UtcNow.AddHours(-_settings.HistoryHours), ct);
                await DelayAsync(TimeSpan.FromSeconds(3), ct);
            }
        }

        if (ct.IsCancellationRequested) return;

        Raise(ConnectionStatus.Connected, "Live ansluten, hämtar historik...");
        if (!historyLoaded)
            await TryLoadHistoryAsync(DateTimeOffset.UtcNow.AddHours(-_settings.HistoryHours), ct);
        Raise(ConnectionStatus.Connected, "Live ansluten");
    }

    private async Task<bool> TryLoadHistoryAsync(DateTimeOffset from, CancellationToken ct)
    {
        try
        {
            var url = $"{_settings.ApiBaseUrl.TrimEnd('/')}/telemetry" +
                      $"?from={Uri.EscapeDataString(from.UtcDateTime.ToString("O"))}&limit={HistoryLimit}";
            if (_settings.DeviceId.Length > 0)
                url += $"&deviceId={Uri.EscapeDataString(_settings.DeviceId)}";

            var items = await _http.GetFromJsonAsync<List<ReadingDto>>(url, JsonOptions, ct);
            foreach (var item in items ?? [])
                Publish(item);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex)
        {
            Raise(ConnectionStatus.Error, $"Kunde inte hämta historik: {ex.Message}");
            return false;
        }
    }

    private void Publish(ReadingDto d)
    {
        if (_settings.DeviceId.Length > 0 && d.DeviceId != _settings.DeviceId)
            return;

        var when = d.MeasuredAt ?? d.ReceivedAt;
        if (when is null || !IsPlausible(d))
            return;

        lock (_gate)
        {
            if (when.Value > _lastSeen) _lastSeen = when.Value;
        }

        ReadingReceived?.Invoke(new BarometerReading(
            d.DeviceId, d.Seq, when.Value.LocalDateTime, d.PressureHpa, d.TemperatureC, d.HumidityPct));
    }

    /// <summary>Gränserna i KONTRAKT.md (BME280:s mätområde). Databasen ska inte ha värden utanför, men grafen ska tåla det.</summary>
    private static bool IsPlausible(ReadingDto d) =>
        double.IsFinite(d.TemperatureC) && d.TemperatureC is >= -40 and <= 85 &&
        double.IsFinite(d.PressureHpa) && d.PressureHpa is >= 300 and <= 1100 &&
        double.IsFinite(d.HumidityPct) && d.HumidityPct is >= 0 and <= 100;

    private DateTimeOffset LastSeen()
    {
        lock (_gate)
        {
            return _lastSeen == DateTimeOffset.MinValue
                ? DateTimeOffset.UtcNow.AddHours(-_settings.HistoryHours)
                : _lastSeen;
        }
    }

    private void Raise(ConnectionStatus status, string text) => StatusChanged?.Invoke(status, text);

    private static async Task DelayAsync(TimeSpan delay, CancellationToken ct)
    {
        try { await Task.Delay(delay, ct); }
        catch (OperationCanceledException) { }
    }

    public void Dispose()
    {
        _http.Dispose();
        if (_hub is not null)
            _ = _hub.DisposeAsync().AsTask();
    }

    /// <summary>SignalR-klientens standardpolicy ger upp efter ett fåtal försök. Skrivbordsappen ska aldrig ge upp.</summary>
    private sealed class ForeverRetryPolicy : IRetryPolicy
    {
        public TimeSpan? NextRetryDelay(RetryContext retryContext) =>
            TimeSpan.FromSeconds(Math.Min(30.0, 2.0 * (retryContext.PreviousRetryCount + 1)));
    }
}
