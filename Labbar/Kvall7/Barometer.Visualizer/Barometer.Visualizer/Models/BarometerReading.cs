namespace Barometer.Visualizer.Models;

/// <summary>
/// Ett mätvärde från BME280 enligt kontraktet i Labbar\Kvall7\KONTRAKT.md.
/// (DeviceId, Seq) är den unika nyckeln. Samma värde kan komma flera gånger
/// (historik och live överlappar, omsändningar) och i fel ordning.
/// </summary>
public record BarometerReading(
    string DeviceId,
    long Seq,
    DateTime Timestamp,     // Mättidpunkt i lokal tid (measuredAt, annars receivedAt)
    double PressureHpa,
    double TemperatureC,
    double HumidityPercent);
