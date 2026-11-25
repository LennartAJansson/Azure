# BuildFeedback – kväll 6: webhook från Azure DevOps till saftblandare

Hela kvällen handlar om en kedja, som vi bygger från noll:

```
Azure DevOps ──Service Hook (build.complete)──> Azure Function ──> Service Bus, topic "build-events"
                                                                         ├─ subscription "lamp"  ──> Raspberry Pi: Flasher
                                                                         └─ subscription "audit" ──> alla byggen, för loggning
                                         failed -> utgång på (saftblandaren), succeeded -> av
```

Kvällen avslutas med att vi exporterar miljön vi byggt till Bicep.

## Innehåll

| Mapp | Vad |
|---|---|
| `BuildFeedback.Contracts` | `BuildFeedbackMessage`, `BuildResults`, gemensamma JSON-inställningar |
| `BuildFeedback.Function` | Azure Function (isolated worker, net10): HTTP-trigger `POST /api/build-events` och Service Bus output binding |
| `Flasher` | Worker Service för Raspberry Pi: `ServiceBusProcessor` (peek-lock), GPIO, systemd |
| `lab` | `main.bicep` med moduler, skripten som skapar, testar, exporterar och river miljön, samt `PI-SETUP.md` |
| `samples` | Payloads från Azure DevOps och `requests.http` |

## Förkunskaper

Azure CLI, Azure Functions Core Tools, .NET SDK 10, Bicep (`az bicep install`), PowerShell 7, en Raspberry Pi med .NET 10 runtime (se `lab/PI-SETUP.md`), ett Azure DevOps-projekt med en pipeline som du kan köra och bryta.

```powershell
az login
dotnet build
```

Första gången: `dotnet list package` och lägg in exakta versioner i `Directory.Packages.props`.

## Tidsupplägg (180 min)

| Tid | Moment |
|---|---|
| 0–15 | Återkoppling, översikt av kedjan |
| 15–40 | Teori och demo: Service Hooks, HTTP-trigger, output binding, Service Bus, peek-lock, systemd |
| 40–70 | Labb A: skapa miljön och publicera Function (steg 1–2) |
| 70–80 | Paus |
| 80–105 | Labb B: Service Hook och test (steg 3–4) |
| 105–140 | Labb C: Raspberry Pi (steg 5) och hela kedjan live (steg 6) |
| 140–165 | Exportera plattformen till Bicep (steg 7) |
| 165–180 | Summering, nedrivning, kostnadskoll |

## Labb

Alla skript ligger i `lab`. Kör dem i den ordningen. Läs in variablerna i nya fönster med `. ./lab-vars.ps1`.

**1. Skapa miljön.** `./00-start.ps1` skapar resource group `BuildFeedback` och kör `main.bicep` med två moduler: `servicebus.bicep` (Standard, topic `build-events` med duplicate detection, subscriptions `lamp` med filterregeln `result IN ('failed', 'succeeded')` och `audit` utan filter, SAS-policies send/listen/explorer) och `functionapp.bicep` (Flex Consumption med lagringskonto, samma modul som kväll 5). Namnen får ett unikt suffix och skrivs till `lab-vars.ps1`. Tar några minuter, så prata teori under tiden.

**2. Publicera Function.** `./01-publish.ps1` sätter App Settings (`ServiceBusConnection` med send-nyckeln och `BuildFeedbackDestination`) och kör `func azure functionapp publish`. Nyckeln sparas aldrig i en fil.

**3. Service Hook och PAT.** `./02-servicehook.ps1` skriver ut URL:en och lägger function-nyckeln i urklipp. Det finns två sätt att skapa hooken:

- *Portalen:* Azure DevOps → Project settings → Service hooks → Create subscription → Web Hooks → *Build completed*. HTTP header `x-functions-key: <nyckeln>` (så hamnar nyckeln inte i URL:en). Resource details: All. Klicka **Test**.
- *Med skript och en PAT:* skapa en Personal Access Token (User settings → Personal access tokens → New Token) med kort giltighetstid och scopes *Service Hooks: Read, write, & manage* och *Project and Team: Read*. Kör `./02-servicehook-api.ps1 -Organization <org> -Project <projekt>` och klistra in token när skriptet frågar. Token visas bara en gång och sparas aldrig av skriptet.

En PAT är en lösenordsliknande token som ger ett skript dina rättigheter, men avgränsade av scopes och ett utgångsdatum. Den hör inte hemma i kod eller repo, och den ska återkallas (Revoke) när den inte behövs. Skillnad mot function-nyckeln: function-nyckeln skyddar vår Function, PAT:en skyddar Azure DevOps.

**4. Test utan Pi.** `./04-test.ps1 -Result failed` och `-Result succeeded`. Skriptet visar antal meddelanden på `lamp` och `audit`: en kopia hamnar på båda, och `audit` samlar upp eftersom ingen lyssnar där. Testa också en trasig payload, som ska ge 400 (`samples/requests.http`). Andra eventtyper än `build.complete` kvitteras med 200 och skickas inte vidare.

**5. Raspberry Pi.** Följ `lab/PI-SETUP.md`: .NET 10 runtime, publicera Flasher för `linux-arm64`, `/etc/flasher.env` med Listen-strängen, topic och subscription (`./03-pi-connection.ps1`), systemd-tjänst.

**6. Hela kedjan.** Bryt pipelinen med flit i Azure DevOps. Service Hooken skickar `build.complete` med `result = failed`, Function lägger meddelandet på topicen, `lamp` släpper igenom det och Flasher tänder utgången. Rätta pipelinen och se att den släcks. Reservplan om nätverket strular: `./04-test.ps1` eller injicera ett meddelande i Service Bus Explorer med `explorer`-policyn.

**7. Exportera miljön till Bicep.** `./05-export.ps1` exporterar miljön ni nyss skapade (`BuildFeedback`): lista resurserna, `az group export`, `az bicep decompile`. Jämför resultatet med `main.bicep`. Har ni en miljö som någon byggt för hand går det lika bra: `./05-export.ps1 -ResourceGroup <gruppen>`.

- Exporten ger ett underlag, inte ett facit. Undertyper under `Microsoft.Web/sites` kan saknas (felmeddelanden om `extensions`, `certificates` och liknande är normala), och hemligheter exporteras inte.
- Städa bort brus: `deployments`, `hostNameBindings`, `networkrulesets`, standardvärden och autogenererade namnparametrar.
- Kör `what-if` mot miljön och se vad som avviker. Det visar varför man städar mallen i stället för att deploya den rakt av.
- Service Hooken ligger i Azure DevOps och ingår inte. Raspberry Pi ligger utanför Azure.
- Exportmappen `lab/export` är gitignorerad. Checka inte in den utan att ha granskat den.

**8. Riv.** `./99-cleanup.ps1`, ta bort Service Hooken i Azure DevOps och återkalla PAT:en. Service Bus Standard har fast timavgift.

## Så fungerar det

- **Function:** `BuildEventFunction` deserialiserar bara de fält vi behöver ur Azure DevOps-payloaden, skapar ett `ServiceBusMessage` och returnerar det tillsammans med HTTP-svaret. Output binding skickar meddelandet. Ett null-meddelande skickas inte.
- **MessageId** är DevOps event-id. Omleverans av samma event tas bort av duplicate detection.
- **Application property `result`** används av filterregeln på `lamp`. Lägg till en tredje subscription med `result = 'failed'` för att prova fler lyssnare.
- **Flasher:** `ServiceBusProcessor` med peek-lock mot subscriptionen `lamp`. Ogiltigt meddelande går till dead-letter, ett kastat fel ger omförsök. `failed` slår på utgången, `succeeded` slår av den, övriga resultat (till exempel `canceled`) lämnar den.
- **Säkerhet:** function-nyckel i header, Send-policy på topicen i Function, Listen-policy på topicen på Pi:n, inget i koden. Nästa steg är identitetsbaserad anslutning, vilket tas i kväll 8.
