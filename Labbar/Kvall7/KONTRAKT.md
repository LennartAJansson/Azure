# Kväll 7 – kontrakt för telemetri (v1)

Gäller allt som skickar eller läser mätvärden: ESP32-firmware, sensorsimulatorn, ingest-Function, consumer, API, Angular och WPF-klienten. Ändras ett fält här ska alla delar följa med.

Kontraktet är ett förslag som utgår från decket (unik nyckel `deviceId + seq`, UTC i databasen, 202 Accepted). Namn på endpoints i avsnitt 4 och 5 är de som `Barometer.Visualizer` förväntar sig som standard och går att ändra.

## 1. Ingest: enhet till Function

```
POST {INGEST_URL}                 t.ex. https://<funktionsapp>.azurewebsites.net/api/ingest
x-device-key: <enhetsnyckel>
Content-Type: application/json
```

```json
{
  "schemaVersion": 1,
  "deviceId": "esp32-A1B2C3D4E5F6",
  "seq": 1234,
  "measuredAt": "2026-11-26T12:34:56Z",
  "temperatureC": 21.37,
  "pressureHpa": 1013.25,
  "humidityPct": 45.10
}
```

| Fält | Regel |
|---|---|
| `schemaVersion` | Heltal, just nu `1`. Okänd version avvisas med 400. |
| `deviceId` | Sträng, 1–64 tecken. ESP32 använder `esp32-` + MAC utan kolon. Måste höra till enhetsnyckeln. |
| `seq` | Heltal ≥ 0, ökar för varje värde och återanvänds aldrig, inte heller efter omstart. Kan ha luckor. |
| `measuredAt` | ISO 8601 i UTC (`Z`). **Valfritt:** saknas om enhetens klocka inte var synkad. Då används `receivedAt`. Får inte ligga mer än 5 minuter fram i tiden. |
| `temperatureC` | −40 … 85 (BME280:s mätområde) |
| `pressureHpa` | 300 … 1100 |
| `humidityPct` | 0 … 100 |

**Svar**

| Status | Betydelse | Enhetens agerande |
|---|---|---|
| 202 | Mottaget (inte färdigbehandlat). Dubblett ger också 202. | Ta bort ur kön |
| 400 / 422 | Ogiltigt värde eller schema | Kasta värdet, logga |
| 401 / 403 | Okänd eller felaktig enhetsnyckel | Kasta värdet, logga tydligt |
| 409 | Redan mottaget (valfritt alternativ till 202 för dubblett) | Ta bort ur kön |
| 408, 429, 5xx, timeout | Tillfälligt fel | Behåll och skicka igen med **samma** `seq` |

Gräns: avvisa body över 1 KB med 413.

## 2. Idempotens

- **Unik nyckel:** `(deviceId, seq)`.
- **Service Bus `MessageId`:** `{deviceId}:{seq}`. Duplicate detection slås på på topicen `telemetry` (fönster högst 5 minuter i labben).
- **SQL:** unikt index på `(DeviceId, Seq)` och `MERGE` eller `INSERT … WHERE NOT EXISTS`. Duplicate detection räcker inte ensamt, eftersom den bara gäller i Service Bus och bara inom tidsfönstret.
- Enheten skickar om med samma `seq` tills den får svar. At-least-once på enheten och idempotent mottagare ger "exakt en gång" i databasen.
- `seq` får inte användas för att räkna förlorade värden. Löpnumret hoppar medvetet vid omstart (firmware reserverar 100 i taget för att spara flash).

## 3. Meddelande på topic `telemetry`

Samma JSON som i avsnitt 1 plus fältet `receivedAt` (UTC, satt av ingest-Function). Om `measuredAt` saknas sätts det till `receivedAt` innan meddelandet publiceras, så att resten av kedjan alltid har en tid att sortera på.

## 4. Läs-API (förslag, byggs av API-labben)

```
GET /api/telemetry?from=<ISO UTC>&to=<ISO UTC>&deviceId=<id>&limit=20000
```

Svar: JSON-array med `Reading`, sorterad stigande på `measuredAt`. `deviceId`, `to` och `limit` är valfria. `from` krävs.

```
GET /api/telemetry/latest?deviceId=<id>      → en Reading
```

`Reading`:

```json
{
  "deviceId": "esp32-A1B2C3D4E5F6",
  "seq": 1234,
  "measuredAt": "2026-11-26T12:34:56Z",
  "receivedAt": "2026-11-26T12:34:57Z",
  "temperatureC": 21.37,
  "pressureHpa": 1013.25,
  "humidityPct": 45.1
}
```

Tid lagras som UTC (`datetime2`) och visas som lokal tid i klienten.

## 5. Realtid: SignalR

- Negotiate: `POST {HUB_URL}/negotiate` (Function med SignalR-binding, `{HUB_URL}` är t.ex. `https://<funktionsapp>.azurewebsites.net/api`).
- Klienter tar emot metoden **`reading`** med en `Reading` (samma JSON som ovan) för varje nytt värde som consumern har sparat.
- Klienten måste tåla dubbletter och omkastad ordning, eftersom live-värden och historik överlappar och simulatorn skickar fel ordning med flit.

## 6. Klientens ansvar (WPF och Angular)

1. Starta live-anslutningen först och hämta sedan historiken, så att inget faller mellan.
2. Slå ihop på `(deviceId, seq)` och sortera på `measuredAt`.
3. Släng värden utanför gränserna i avsnitt 1. Databasen ska inte innehålla dem, men grafen ska inte gå sönder om den gör det.
