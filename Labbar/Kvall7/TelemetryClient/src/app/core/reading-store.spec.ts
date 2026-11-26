import { describe, expect, it } from 'vitest';
import { Reading, mergeReadings, toReading } from './reading-store';

const reading = (seq: number, minute: number, over: Partial<Reading> = {}): Reading => ({
  deviceId: 'esp32-A',
  seq,
  measuredAt: new Date(Date.UTC(2026, 10, 26, 12, minute)).toISOString(),
  receivedAt: new Date(Date.UTC(2026, 10, 26, 12, minute, 1)).toISOString(),
  temperatureC: 21.5,
  pressureHpa: 1013,
  humidityPct: 40,
  ...over,
});

describe('mergeReadings', () => {
  it('räknar en dubblett (samma deviceId + seq) bara en gång', () => {
    const merged = mergeReadings([reading(1, 0)], [reading(1, 0), reading(2, 1), reading(2, 1)]);
    expect(merged.map((r) => r.seq)).toEqual([1, 2]);
  });

  it('skiljer på enheter med samma seq', () => {
    const merged = mergeReadings([reading(1, 0)], [reading(1, 0, { deviceId: 'esp32-B' })]);
    expect(merged).toHaveLength(2);
  });

  it('sorterar på mättid även när värden kommer i fel ordning', () => {
    const merged = mergeReadings([reading(3, 2)], [reading(1, 0), reading(2, 1)]);
    expect(merged.map((r) => r.seq)).toEqual([1, 2, 3]);
  });

  it('släpper orimliga värden', () => {
    const merged = mergeReadings([], [
      reading(1, 0, { temperatureC: 400 }),
      reading(2, 1, { pressureHpa: Number.NaN }),
      reading(3, 2, { humidityPct: -5 }),
      reading(4, 3),
    ]);
    expect(merged.map((r) => r.seq)).toEqual([4]);
  });

  it('behåller de senaste när taket nås', () => {
    const merged = mergeReadings([], [reading(1, 0), reading(2, 1), reading(3, 2)], 2);
    expect(merged.map((r) => r.seq)).toEqual([2, 3]);
  });

  it('ändrar inte indata och returnerar en ny array', () => {
    const existing = [reading(1, 0)];
    const merged = mergeReadings(existing, [reading(2, 1)]);
    expect(existing).toHaveLength(1);
    expect(merged).not.toBe(existing);
  });
});

describe('toReading', () => {
  it('tolkar camelCase', () => {
    expect(toReading(reading(7, 3))).toEqual(reading(7, 3));
  });

  it('tolkar PascalCase från servern', () => {
    const r = reading(7, 3);
    const pascal = {
      DeviceId: r.deviceId, Seq: r.seq, MeasuredAt: r.measuredAt, ReceivedAt: r.receivedAt,
      TemperatureC: r.temperatureC, PressureHpa: r.pressureHpa, HumidityPct: r.humidityPct,
    };
    expect(toReading(pascal)).toEqual(r);
  });

  it('ger null för något som inte är ett objekt', () => {
    expect(toReading(null)).toBeNull();
    expect(toReading('text')).toBeNull();
  });
});
