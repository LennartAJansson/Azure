/** Ett mätvärde enligt KONTRAKT.md (samma form från API:t och från SignalR). */
export interface Reading {
  deviceId: string;
  seq: number;
  measuredAt: string;
  receivedAt: string;
  temperatureC: number;
  pressureHpa: number;
  humidityPct: number;
}

export const key = (r: Pick<Reading, 'deviceId' | 'seq'>): string => `${r.deviceId}:${r.seq}`;

/** Orimliga värden ritas aldrig (kontraktets gränser). */
export function isPlausible(r: Reading): boolean {
  return (
    Number.isFinite(r.temperatureC) && r.temperatureC >= -40 && r.temperatureC <= 85 &&
    Number.isFinite(r.pressureHpa) && r.pressureHpa >= 300 && r.pressureHpa <= 1100 &&
    Number.isFinite(r.humidityPct) && r.humidityPct >= 0 && r.humidityPct <= 100 &&
    Number.isFinite(Date.parse(r.measuredAt))
  );
}

/**
 * Slår ihop nya mätvärden med de som redan finns. Detta är klientens del av idempotensen:
 *  - dubbletter (samma deviceId + seq) räknas en gång, oavsett om de kom från historik, SignalR eller båda
 *  - värden kan komma i fel ordning (historik efter live) - resultatet sorteras alltid på mättid
 *  - ett tak på antal punkter håller grafen snabb; äldst tas bort först
 * Returnerar en NY array (signaler jämför på referens).
 */
export function mergeReadings(existing: readonly Reading[], incoming: readonly Reading[], max = 5000): Reading[] {
  const byKey = new Map<string, Reading>();
  for (const r of existing) byKey.set(key(r), r);
  for (const r of incoming) {
    if (isPlausible(r) && !byKey.has(key(r))) byKey.set(key(r), r);
  }
  const all = [...byKey.values()].sort(
    (a, b) => Date.parse(a.measuredAt) - Date.parse(b.measuredAt) || a.seq - b.seq,
  );
  return all.length > max ? all.slice(all.length - max) : all;
}

/**
 * Tolkar ett meddelande från SignalR. Fältnamnen jämförs utan hänsyn till skiftläge, så att klienten
 * fungerar oavsett om servern skickar "seq" eller "Seq". Returnerar null om det inte är ett objekt.
 */
export function toReading(raw: unknown): Reading | null {
  if (typeof raw !== 'object' || raw === null) return null;
  const o: Record<string, unknown> = {};
  for (const [k, v] of Object.entries(raw)) o[k.toLowerCase()] = v;
  return {
    deviceId: String(o['deviceid'] ?? ''),
    seq: Number(o['seq']),
    measuredAt: String(o['measuredat']),
    receivedAt: String(o['receivedat']),
    temperatureC: Number(o['temperaturec']),
    pressureHpa: Number(o['pressurehpa']),
    humidityPct: Number(o['humiditypct']),
  };
}
