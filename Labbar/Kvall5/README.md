# Kväll 5 – Service Bus och Functions (SAS-anslutning)

Allt för kvällen ligger här i egna kopior: `MessagingApi\`, `MessageFunctions\`, `modules\` (Bicep) och skripten.
`Infra\` och tidigare labbar är orörda. Kräver `az login`, Docker Desktop och Azure Functions Core Tools (`winget install Microsoft.Azure.FunctionsCoreTools`, öppna ett nytt fönster efteråt).
Anslutningen mot Service Bus är **SAS** (connection string) med separata policies: *send* (API:t), *listen* (Functionen) och *explorer* (Manage, bara för Explorer).

```
Labbar\Kvall5\
  00-start.ps1  01-emulator.ps1  02-run-api.ps1  03-run-function.ps1
  04-deploy-function.ps1  05-explorer.ps1  06-status.ps1  99-cleanup.ps1
  main.bicep  modules\   (servicebus, functionapp)
  docker-compose.yml  emulator-config.json
  MessagingApi\  MessageFunctions\
```

## Flödet
```
MessagingApi ──Send──> topic "demo" ──> subscription "consumer" ──Listen──> Function "consumer"
  (localhost)           duplicate detection på        MaxDeliveryCount = 3        (lokalt eller Azure)
                                                       └─> dead-letter vid fel
```

## Gör så här
| Steg | Gör |
|---|---|
| 1 | `./00-start.ps1` – resource group `rg-azure-kvall5`: Service Bus Standard (topic `demo`, subscription `consumer`) och Function App (Flex Consumption). Tar några minuter, fortsätt med steg 2 under tiden. Skriver `lab-vars.ps1`. |
| 2 | `./01-emulator.ps1` – emulator, SQL Edge och Azurite i Docker. Väntar tills `http://localhost:5300/health` svarar. |
| 3 | `./02-run-api.ps1` i ett fönster (lokalt mot emulatorn). Anropa med `MessagingApi\MessagingApi.http`. |
| 4 | `./03-run-function.ps1` i ett andra fönster. Skicka `POST /messages` och se Functionen logga meddelandet. |
| 5 | **Poison:** `POST /messages/poison`. Se i Function-loggen hur försök 1, 2, 3 kastar fel, alla inom samma sekund (ett kastat fel släpper låset direkt). Därefter flyttas meddelandet till dead-letter (lokalt syns det bara i loggen, se nedan). |
| 6 | **Duplicate detection:** `POST /messages/duplicate`. Två skickade, ett mottaget. |
| 7 | `./04-deploy-function.ps1` – hämtar *listen*-nyckeln, sätter App Setting `ServiceBusConnection` och publicerar. Stoppa lokala Functionen. Kör sedan `./02-run-api.ps1 -Cloud` i ett nytt fönster, skicka igen och kör `./06-status.ps1`. Förväntat efter ett vanligt och ett poison-meddelande: `active 0`, `deadletter 1`. |
| 8 | **Explorer mot molnet:** `./05-explorer.ps1` (connection string i urklippet). Öppna Service Bus Explorer (File → Connect), titta på subscription `consumer`, dead-letter och `DeadLetterReason`. Skicka om ett meddelande därifrån, injicera ett eget. |
| 9 | `./99-cleanup.ps1` – riv ned **direkt**. Service Bus Standard har en fast timavgift. |

## Installera Service Bus Explorer
```powershell
winget install --id paolosalvatori.ServiceBusExplorer.Preview --exact
winget list servicebusexplorer
```
Zip-installation (version 6.3.0 i vår miljö). Connection string: `./05-explorer.ps1` → *File → Connect → Enter connection string manually*.

## Emulatorn och Explorer
- Den fristående Service Bus Explorer **fungerar inte mot emulatorn**. Den används därför mot molnet (steg 8).
- Lokalt följer ni leveransförsöken i Function-loggen (`försök 1/2/3`). Dead-letter-kön ser ni i molnet.
- Emulatorns hanteringsport är 5300 (health check). Meddelanden går på 5672.
- Ändrar ni `emulator-config.json`: kör `./01-emulator.ps1 -Down` och sedan `./01-emulator.ps1`. `docker start` behåller den gamla konfigurationen.
- Duplicate detection-fönstret i emulatorn får vara högst 5 minuter (längre ger krasch, exit 139). Konfigurationen använder PT5M.
- Rent utskrift från Functionen: `./03-run-function.ps1 | Select-String "Mottaget|Klart|Executed"`.
- Core Tools skriver en varning om att använda `dotnet run` för isolated worker. Den är ofarlig.

## Loggar i molnet (Flex Consumption)
- Flex Consumption saknar logstream (`func azure functionapp logstream` ger felmeddelande) och labben skapar ingen Application Insights. Därför finns inga Function-loggar i Azure.
- Använd `./06-status.ps1` (antal active och dead-letter) och Explorer för att se att kedjan fungerar. Verifierat: vanligt meddelande konsumeras, poison hamnar i dead-letter.
- Vill ni ha loggar i molnet: lägg till Application Insights (Log Analytics workspace, App Insights och appsettingen `APPLICATIONINSIGHTS_CONNECTION_STRING`) i `functionapp.bicep`.
- Duplicate detection visas lokalt (loggen visar ett `Mottaget`). I molnet saknas loggen som bevis.

## Vad är nytt jämfört med kväll 4
- `modules\servicebus.bicep` och `modules\functionapp.bicep` (nya). Ingen SQL, Key Vault eller Static Web Apps i kväll.
- Function App på **Flex Consumption** (Linux Consumption pensioneras 30 september 2028).
- SAS-nycklar hämtas med `az` när de behövs och sparas aldrig i filer. `lab-vars.ps1` innehåller bara namn.

## Felsökning
- `lab-vars.ps1` innehåller `$rg`, `$location`, `$sbNamespace`, `$sbFqdn`, `$topic`, `$subscription`, `$func` och `$funcHost`. Läs in med `. ./lab-vars.ps1` i varje nytt fönster.
- Emulatorn startar inte: kontrollera att Docker Desktop kör och att portarna 5672, 5300 och 10000–10002 är lediga. `docker compose logs emulator`.
- `00-start.ps1` ger fel för Function App: Flex Consumption eller runtime `dotnet-isolated 10.0` saknas i regionen. Prova `-Location westeurope`.
- Triggern startar inte lokalt: `local.settings.json` saknas eller Azurite kör inte (`docker ps`).
- Inga meddelanden i molnet: kontrollera att App Setting `ServiceBusConnection` finns (`az functionapp config appsettings list`) och att Functionen har publicerats.
- `Unauthorized`: fel policy. *send* kan inte lyssna och *listen* kan inte skicka.
- Samma `MessageId` skickas igen efter mer än 5 minuter: duplicate detection-fönstret har gått ut och meddelandet släpps igenom.

## Verifierat (2026-11-18)
- `dotnet build` ok, emulatorn kör med `UseDevelopmentEmulator=true`.
- Lokalt: meddelande konsumeras, poison ger försök 1/2/3 och därefter dead-letter, duplicate detection filtrerar bort dubbletten.
- Moln: Flex Consumption med `dotnet-isolated 10.0` i swedencentral, `func azure functionapp publish` fungerar, vanligt meddelande konsumeras och poison hamnar i dead-letter (`deadLetterMessageCount 1`).

## Kvar att verifiera
- Explorer mot molnet med *explorer*-policyn: dead-letter, `DeadLetterReason`, resubmit.
- `./99-cleanup.ps1` och att `./00-start.ps1` går igenom på nytt från början.
- Att lagringskontot tillåter nyckelbaserad åtkomst i deltagarnas prenumerationer (annars blockeras `AzureWebJobsStorage`).
