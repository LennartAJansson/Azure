# =============================================================================
# Status - ser kedjan frisk ut?
#
#   ./06-status.ps1
#
# Visar: antal meddelanden i subscriptionen och dead-letter, API:ets /healthz och senaste
# värde per enhet, samt antal rader i databasen (om sqlcmd finns).
# Dead-letter > 0 betyder att consumern kastade fel fem gånger i rad för samma meddelande.
# =============================================================================
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\lab-vars.ps1"

Write-Host "== Service Bus: $topic / $subscription" -ForegroundColor Cyan
az servicebus topic subscription show --resource-group $rg --namespace-name $sbNamespace --topic-name $topic --name $subscription `
    --query "{aktiva:countDetails.activeMessageCount, deadLetter:countDetails.deadLetterMessageCount, totalt:messageCount}" -o table

Write-Host ""
Write-Host "== API https://$appHost" -ForegroundColor Cyan
try {
    (Invoke-RestMethod "https://$appHost/healthz" -TimeoutSec 30) | ConvertTo-Json -Compress | Write-Host
    Invoke-RestMethod "https://$appHost/api/telemetry/latest" -TimeoutSec 60 | Format-Table deviceId, seq, measuredAt, temperatureC, pressureHpa, humidityPct
}
catch { Write-Host "API svarar inte: $($_.Exception.Message)" -ForegroundColor Red }

Write-Host "== Databas" -ForegroundColor Cyan
# Det finns två olika "sqlcmd": go-sqlcmd (version 1.x, behövs) och den gamla ODBC-varianten (16.x).
# Den gamla kan ligga först i PATH och känner inte igen --authentication-method. Välj rätt exe här.
$sqlcmdExe = Get-Command sqlcmd -All -ErrorAction SilentlyContinue |
    Where-Object { $_.Version.Major -eq 1 } | Select-Object -First 1 -ExpandProperty Source
if ($sqlcmdExe) {
    & $sqlcmdExe -S $sqlFqdn -d $db --authentication-method ActiveDirectoryDefault -Q "SELECT DeviceId, COUNT(*) AS Rader, MIN(Seq) AS MinSeq, MAX(Seq) AS MaxSeq, COUNT(DISTINCT Seq) AS UnikaSeq FROM dbo.Telemetry GROUP BY DeviceId"
}
else {
    Write-Host "go-sqlcmd saknas (winget install sqlcmd) - hoppar över radräkning." -ForegroundColor Yellow
}
