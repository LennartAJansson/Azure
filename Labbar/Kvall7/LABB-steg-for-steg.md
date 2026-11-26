# Kväll 7 – Labb steg för steg

Ingest, idempotens och realtid. Följ stegen i ordning. Alla kommandon körs i PowerShell 7 i mappen `Labbar\Kvall7`.

Målet: ni skickar mätvärden från en simulator, ser dem passera Azure Functions, Service Bus, SQL och SignalR, och ser dem dyka upp i en live-graf i webbläsaren. Sedan skickar ni medvetet trasig data och ser att flödet klarar det.

```
Simulator / ESP32 --> Function "ingest" --> Service Bus topic "telemetry"
                                                  |
Function "telemetry-consumer" <-------------------+
   |--> Azure SQL   (unikt index = idempotens)
   '--> SignalR Service --> Angular (Static Web Apps)
Angular --> TelemetryApi (App Service) --> Azure SQL   (historik)
```

---

## Steg 0 – Förberedelser (görs en gång)

Ni behöver följande installerat. Kontrollera med kommandona till höger.

| Verktyg | Kontroll | Installera |
|---|---|---|
| PowerShell 7 | `pwsh --version` | `winget install Microsoft.PowerShell` |
| Azure CLI | `az --version` | `winget install Microsoft.AzureCLI` |
| .NET 10 SDK | `dotnet --version` | `winget install Microsoft.DotNet.SDK.10` |
| Node 22 och npm | `node --version` | `winget install OpenJS.NodeJS.LTS` |
| Azure Functions Core Tools | `func --version` | `winget install Microsoft.Azure.FunctionsCoreTools` |
| go-sqlcmd (version 1.x) | `Get-Command sqlcmd -All` (en post ska ha version 1.x) | `winget install sqlcmd` |

1. Öppna ett nytt PowerShell 7-fönster.
2. Gå till labbmappen:
   ```powershell
   cd D:\Kvällskurs\Azure\Labbar\Kvall7
   ```
3. Logga in i Azure och kontrollera prenumerationen:
   ```powershell
   az login
   az account show --query name -o tsv
   ```
4. Om skript blockeras av körningspolicyn:
   ```powershell
   Set-ExecutionPolicy -Scope Process Bypass
   ```

---

## Steg 1 – Läs kontraktet (5 min)

Öppna `KONTRAKT.md`. Det beskriver exakt vad sensorn skickar och vad ingest svarar. Lägg märke till tre saker:

1. Nyckeln för ett mätvärde är `deviceId` + `seq`.
2. Svaret `202` betyder "mottaget", inte "färdigbehandlat".
3. Vid tillfälligt fel skickar sensorn om med **samma** `seq`.

---

## Steg 2 – Skapa hela miljön med Bicep (5–10 min)

```powershell
./00-start.ps1
```

Skriptet gör följande:

1. Läser vem ni är (blir Entra-admin på SQL-servern) och er publika IP (SQL-brandväggen).
2. Skapar resource group `rg-azure-kvall7`.
3. Kör `main.bicep`, som skapar:
   - Azure SQL (endast Entra-inloggning) med databasen `telemetry`
   - App Service för API:t (Managed Identity)
   - Service Bus Standard med topic `telemetry` (duplicate detection) och subscription `consumer`
   - Function App på Flex Consumption (Managed Identity)
   - SignalR Service (Free, serverless)
   - Static Web Apps (Free)
4. Skriver alla namn till `lab-vars.ps1`. Där finns inga hemligheter.

**Det går att fortsätta med steg 1 och 3 att läsa medan deployen kör.**

Kontroll: skriptet slutar med "Klart" och en lista med namn. Öppna `lab-vars.ps1` och titta. Om `swedencentral` saknar något, kör om med `./00-start.ps1 -Location westeurope`.

---

## Steg 3 – Skapa tabellen och databasanvändarna (1 min)

```powershell
./00b-create-db-users.ps1
```

Skriptet gör två saker:

1. Kör `sql\schema.sql`: tabellen `dbo.Telemetry` med ett **unikt index på (DeviceId, Seq)**. Det indexet är hela idempotensen.
2. Skapar en databasanvändare per Managed Identity:
   - API:t får bara läsa (`db_datareader`)
   - Function Appen får läsa och skriva (`db_datareader` + `db_datawriter`)

Kontroll: "Användarna skapade". Skriptet kan köras om utan fel. Om `sqlcmd` saknas skriver skriptet ut SQL:en så att ni kan köra den i VS Code (mssql-tillägget) eller SSMS.

---

## Steg 4 – Deploya funktionerna (3–5 min)

```powershell
./01-deploy-functions.ps1
```

Skriptet gör följande:

1. Hämtar Service Bus-nycklarna `send` och `listen` och SignalR-nyckeln från Azure.
2. Skapar en slumpad enhetsnyckel första gången.
3. Sätter allt som App Settings. **Inga nycklar skrivs till fil.**
4. Publicerar projektet `TelemetryFunctions` med `func azure functionapp publish`.

Tre funktioner ska listas efter publiceringen:

- `ingest` – POST `/api/ingest`
- `telemetry-consumer` – Service Bus-trigger
- `negotiate` – POST `/api/negotiate`

Prova ingest direkt, med fel nyckel först:

```powershell
. ./lab-vars.ps1
Invoke-WebRequest $ingestUrl -Method Post -Body '{}' -ContentType application/json -SkipHttpErrorCheck | Select-Object StatusCode
```

Förväntat: `401`. Det visar att nyckelkontrollen fungerar.

---

## Steg 5 – Deploya API:t (2 min)

```powershell
./02-deploy-api.ps1
```

Skriptet bygger, publicerar och deployar `TelemetryApi` som zip. Kontroll i webbläsaren (adressen skrivs ut):

- `https://<app>.azurewebsites.net/healthz` ger `{"status":"ok"}`
- `https://<app>.azurewebsites.net/api/telemetry/latest` ger `[]` (inga värden ännu)
- `https://<app>.azurewebsites.net/scalar` visar API-dokumentationen

Första anropet mot databasen kan ta en halv minut om serverless-databasen sover.

---

## Steg 6 – Deploya Angular-klienten (3 min)

```powershell
./03-deploy-client.ps1
```

Skriptet gör följande:

1. Kör `npm ci`, enhetstesterna och bygget.
2. Skriver `config.json` i byggmappen med API-adressen och SignalR-adressen. Samma bygge fungerar alltså i alla miljöer.
3. Hämtar deployment token från Azure och deployar till Static Web Apps.

Öppna adressen som skrivs ut. Ni ska se tre tomma diagram och statusen **Live** (grön). Om statusen är Offline, se felsökningen längst ner.

**Genväg:** steg 3–6 kan köras i ett svep med `./04-all.ps1`.

---

## Steg 7 – Skicka mätvärden (5 min)

Låt webbläsaren med klienten vara synlig och starta simulatorn:

```powershell
./05-simulate.ps1
```

Ett värde skickas var 2:a sekund. I terminalen syns `OK seq ... -> 202`. I webbläsaren ska graferna börja ritas inom några sekunder.

Avsluta med Ctrl+C. Simulatorn skriver en sammanfattning.

Kontrollera att allt kom fram:

```powershell
./06-status.ps1
```

Förväntat:

- Service Bus: `aktiva 0`, `deadLetter 0`
- API: `latest` visar ert senaste värde
- Databasen: en rad per skickat värde, och `Rader` är lika med `UnikaSeq`

Ladda om webbsidan. Historiken ska hämtas från API:t och fortsätta i samma graf. Det visar att historik och live slås ihop utan hack i linjen.

---

## Steg 8 – Skicka trasig data

Kör en feltyp i taget. Titta efter varje körning på terminalen, grafen och `./06-status.ps1`. Gör gärna kort körning med `-Count 30`.

### 8a – Dubbletter

```powershell
./05-simulate.ps1 -DuplicateRate 0.3 -Count 30
```

Simulatorn skickar 30 % av värdena två gånger. **Båda svaren blir 202.** Fråga er: hur många rader blev det i databasen? Svar: bara en per `seq`. Service Bus duplicate detection stoppar många av dem, och det unika indexet stoppar resten. Grafen visar en punkt per värde.

### 8b – Luckor

```powershell
./05-simulate.ps1 -MissingRate 0.2 -Count 30
```

Vissa `seq` används men skickas aldrig. Inget fel uppstår. Läs avsnitt 2 i kontraktet: `seq` får aldrig användas för att räkna förlorade värden.

### 8c – Orimliga värden

```powershell
./05-simulate.ps1 -InvalidRate 0.2 -Count 30
```

Temperatur 400 grader. Simulatorn visar `422` för dessa. Värdena når aldrig Service Bus eller databasen. Det är ingest-funktionens validering som stoppar dem.

### 8d – Fel ordning

```powershell
./05-simulate.ps1 -ReorderRate 0.3 -Count 30
```

Vissa värden skickas efter nästa. Grafen sorterar på mättid, så linjen ser ändå rätt ut.

### 8e – Allt på en gång

```powershell
./05-simulate.ps1 -Chaos
```

Dubbletter, luckor, orimliga värden och fel ordning samtidigt. Kör i en minut och avsluta med Ctrl+C. Kör sedan:

```powershell
./06-status.ps1
```

**Kontrollfråga:** är `Rader` lika med `UnikaSeq`? Om ja är flödet idempotent. Om `deadLetter` är större än noll har consumern kastat fel fem gånger för samma meddelande. Då är något fel, till exempel databasbehörigheten.

### 8f – Utan tidsstämpel

```powershell
./05-simulate.ps1 -NoMeasuredAt -Count 10
```

Sensorn skickar ingen `measuredAt`. Ingest sätter då mottagningstiden. Det är det som händer när ESP32:ns klocka inte hunnit synkas.

---

## Steg 9 – Följ flödet i Service Bus Explorer (valfritt, 10 min)

1. Öppna Service Bus-namespace i Azure-portalen (resource group `rg-azure-kvall7`).
2. Gå till `Service Bus Explorer`, välj topic `telemetry`, subscription `consumer`.
3. Kör `./05-simulate.ps1` i terminalen. Meddelandena konsumeras direkt, så kön är oftast tom.
4. Prova att stoppa consumern så att meddelandena hopar sig:
   ```powershell
   . ./lab-vars.ps1
   az functionapp stop --resource-group $rg --name $func
   ./05-simulate.ps1 -Count 10
   ```
   Titta på `Active`-räknaren. Starta sedan igen:
   ```powershell
   az functionapp start --resource-group $rg --name $func
   ```
   Meddelandena bearbetas och grafen fylls på. Det är poängen med att ingest bara lägger på kön.

---

## Steg 10 – Demo: ESP32-S3 (instruktören, ca 10 min)

Samma endpoint som simulatorn. Ingen firmware genomgås.

1. Hämta adress och nyckel:
   ```powershell
   ./01-deploy-functions.ps1 -ShowDeviceKey
   ```
2. Lägg raderna i `Barometer\.env`:
   ```
   WIFI_SSID=...
   WIFI_PASS=...
   INGEST_URL=https://<funktionsapp>.azurewebsites.net/api/ingest
   DEVICE_KEY=<nyckeln>
   ```
3. Bygg och ladda upp med PlatformIO i VS Code. Öppna Serial Monitor.
4. Testa utan sensor:
   ```powershell
   cd Barometer
   ./test-ingest.ps1
   ```
5. Visa grafen: enheten dyker upp med id `esp32-<MAC>`. Dra ur strömmen en stund och sätt tillbaka. Sekvensnumret fortsätter utan att återanvändas.

---

## Steg 11 – Riv ned (alltid, 2 min)

Service Bus Standard har en fast timavgift. Riv ned samma kväll.

```powershell
./99-cleanup.ps1
```

Kontrollera att resource group är borta efter någon minut:

```powershell
az group list -o table
```

Koden finns kvar, så allt kan återskapas med `./00-start.ps1` och `./04-all.ps1`.

---

## Felsökning

| Symptom | Trolig orsak | Åtgärd |
|---|---|---|
| `00-start.ps1`: regionen saknar en tjänst | Static Web Apps Free finns inte i alla regioner, Flex Consumption eller SignalR kan saknas | Kör om med `-Location westeurope` |
| `00b`: "Login failed" eller `CREATE USER` misslyckas | Ni är inte Entra-admin, eller fel IP i brandväggen | Kör `00-start.ps1` igen (uppdaterar IP) och kör `az login` på nytt |
| `01`: `func` hittas inte | Core Tools saknas | `winget install Microsoft.Azure.FunctionsCoreTools`, öppna ny terminal |
| `01`: bygget misslyckas | SignalR-paketet eller en namnrymd | Läs felet, kontrollera paketversionen i `Directory.Packages.props` |
| Simulatorn ger `401` | Fel eller saknad enhetsnyckel | Kör `./01-deploy-functions.ps1` om |
| Simulatorn ger `5xx` upprepade gånger | Funktionen startar kallt eller saknar App Setting | Vänta en minut. Kontrollera att `ServiceBusSendConnection` finns: `az functionapp config appsettings list -g rg-azure-kvall7 -n <func> -o table` |
| Meddelanden i dead-letter | Consumern får fel mot SQL (behörighet eller sovande databas) | Kör `00b` igen, kontrollera `ConnectionStrings__TelemetryDb`, titta i Function-loggen i portalen |
| Klienten visar Offline | `negotiate` nås inte eller CORS saknas | Öppna webbläsarens utvecklarverktyg (F12), fliken Nätverk. Kontrollera att `config.json` har rätt `hubUrl` |
| Klienten visar Live men inga punkter | Inga värden skickade, eller värdena ligger utanför de senaste 6 timmarna | Kör `./05-simulate.ps1` |
| Första anropet mot API:t tar lång tid | Serverless-databasen vaknar | Vänta, försök igen |
| SignalR tar slut på meddelanden | Free-nivån tillåter 20 000 per dygn | Kör kortare pass eller `-IntervalSeconds 10` |
| `99-cleanup.ps1`: `lab-vars.ps1` saknas | Redan rivet | Ta bort resource group manuellt: `az group delete -n rg-azure-kvall7 --yes` |

---

## Ordlista

| Begrepp | Betydelse |
|---|---|
| Ingest | Dörren in till systemet: tar emot, validerar och lägger på kön |
| 202 Accepted | Mottaget, inte färdigbehandlat |
| At-least-once | Ett meddelande kommer fram minst en gång, kanske flera |
| Idempotens | Samma meddelande flera gånger ger samma resultat som en gång |
| Duplicate detection | Service Bus släpper bara igenom första meddelandet med samma `MessageId` inom ett tidsfönster |
| Unikt index | Databasens garanti att `(DeviceId, Seq)` bara finns en gång |
| Negotiate | Klientens första anrop som ger adress och token till SignalR |
| Dead-letter | Kö för meddelanden som misslyckats för många gånger |
| Felinjektion | Medvetet trasig data i test |

## Vem skyddar mot dubbletter?

1. **Sensorn** skickar om med samma `seq` och återanvänder aldrig ett `seq`.
2. **Service Bus** släpper bara igenom första meddelandet med samma `MessageId` (`deviceId:seq`), men bara inom tidsfönstret (10 minuter här).
3. **Databasen** har ett unikt index på `(DeviceId, Seq)`. Det är det enda skyddet som aldrig tar slut.
4. **Klienten** slår ihop historik och live-värden på `(deviceId, seq)`.
