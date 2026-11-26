# Kväll 7 – Ingest, idempotens och realtid

Hela kedjan från sensor till webbläsare, uppsatt med Bicep och skript. Inget hemarbete: `00-start.ps1` skapar allt.

```
ESP32 / simulator --HTTPS--> Function "ingest" --> Service Bus topic "telemetry"
                                                        |
Function "telemetry-consumer" <-------------------------+
     |--> Azure SQL   (unikt index på DeviceId + Seq = idempotens)
     '--> SignalR Service --WebSocket--> Angular (Static Web Apps)
Angular --HTTPS--> TelemetryApi (App Service) --> Azure SQL   (historik, senaste värde)
```

Kontraktet mellan sensor och moln står i [KONTRAKT.md](KONTRAKT.md). Läs det först.

## Innehåll

| Mapp / fil | Vad |
|---|---|
| `main.bicep`, `modules/` | SQL (Entra-only), App Service, Service Bus, Function App (Flex Consumption), SignalR (Free, serverless), Static Web Apps |
| `TelemetryFunctions/` | Tre funktioner: `ingest` (HTTP → topic), `telemetry-consumer` (topic → SQL + SignalR), `negotiate` (SignalR-biljett) |
| `TelemetryApi/` | `GET /api/telemetry?from&to&deviceId&limit`, `GET /api/telemetry/latest`, `/healthz`, `/scalar` |
| `TelemetryClient/` | Angular: live-graf (SVG) med historik + SignalR, dedupe på (deviceId, seq) |
| `sql/schema.sql` | Tabell + unikt index |
| `Barometer/`, `Barometer.Visualizer/` | ESP32-firmware (instruktörens demo) och WPF-visaren, båda mot samma ingest/API |

## Gör så här

```powershell
az login
./00-start.ps1          # Bicep, ~5-10 min. Skriver lab-vars.ps1 (bara namn)
./04-all.ps1            # databas + funktioner + API + klient (eller steg för steg: 00b, 01, 02, 03)
./05-simulate.ps1       # skicka mätvärden, öppna klienten (adressen skrivs ut av 03)
./99-cleanup.ps1        # riv ned samma kväll (Service Bus Standard kostar per timme)
```

Förkunskaper på datorn: Azure CLI, .NET 10 SDK, Node 22, Azure Functions Core Tools, `sqlcmd` (`winget install sqlcmd`), PowerShell 7.

## Felinjektion – det här ska ni se

```powershell
./05-simulate.ps1 -DuplicateRate 0.3     # dubbletter: svar 202, men EN rad och EN punkt
./05-simulate.ps1 -MissingRate 0.2       # luckor i seq: inget fel
./05-simulate.ps1 -InvalidRate 0.2       # temperatur 400: 422, når aldrig databasen
./05-simulate.ps1 -ReorderRate 0.3       # fel ordning: grafen sorteras på mättid
./05-simulate.ps1 -Chaos                 # allt på en gång
./06-status.ps1                          # topic, dead-letter, API, rader i databasen
```

Kontrollfråga: `UnikaSeq` ska vara lika med `Rader` i `06-status.ps1` – annars är något inte idempotent.

## Lager för lager: vem skyddar mot dubbletter?

1. **Sensorn** återanvänder samma `seq` vid omförsök (och aldrig efter omstart, NVS-block).
2. **Service Bus** släpper bara igenom första meddelandet med samma `MessageId` (`deviceId:seq`) inom tidsfönstret (10 min här).
3. **Databasen** har unikt index på (`DeviceId`, `Seq`). Detta är det enda skyddet som aldrig tar slut – de två ovan är optimeringar.
4. **Klienten** slår ihop historik och live på (`deviceId`, `seq`).

## ESP32

I `Barometer/.env` (se `.env.example`):

```
INGEST_URL=https://<funktionsapp>.azurewebsites.net/api/ingest
DEVICE_KEY=<från ./01-deploy-functions.ps1 -ShowDeviceKey>
```

Testa utan sensor: `Barometer/test-ingest.ps1`.

## Designval att prata om

- **Ingest skriver inte till databasen.** Den svarar 202 när Service Bus tagit emot. Databasen kan vara nere utan att sensorn märker det.
- **`ServiceBusSender` i stället för output binding** (lärdom från kväll 6).
- **Två nycklar** i Function Appen: `send` för ingest, `listen` för consumern. Minsta möjliga behörighet.
- **SQL utan lösenord**: Managed Identity för både API och funktioner, `Authentication=Active Directory Default`.
- **Consumer skickar till SignalR även för en dubblett.** Ofarligt (klienten slår ihop), och ett omförsök efter ett halvfärdigt steg tappar aldrig live-uppdateringen.
- **SignalR Free** tillåter 20 000 meddelanden per dygn. Simulatorn vid 2 s intervall ger 43 200 – kör kortare pass eller `-IntervalSeconds 10`.
- **Enhetsnyckel** är ett förenklat steg. Kväll 8 tar upp identitet och hemligheter på riktigt.

## Vad som inte är testat

Bicep är kompilerat med Bicep CLI och Angular-klienten är byggd och enhetstestad. C#-projekten och PowerShell-skripten är skrivna men **inte kompilerade eller körda** (ingen .NET SDK eller PowerShell i skrivmiljön). Kör `dotnet build` först och läs ev. felmeddelanden – paketet `Microsoft.Azure.Functions.Worker.Extensions.SignalRService` är satt till `2.*`.
