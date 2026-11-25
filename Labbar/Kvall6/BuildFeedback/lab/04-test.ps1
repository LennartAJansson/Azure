# =============================================================================
# Steg 4 - Skicka ett exempel-bygge till den publicerade Function
#
#   ./04-test.ps1 -Result failed
#   ./04-test.ps1 -Result succeeded
#
# Visar sedan antal meddelanden på subscriptionerna lamp och audit. Är Flasher
# igång tömmer den lamp direkt. audit har ingen lyssnare och samlar alla bygge.
# =============================================================================
param(
    [ValidateSet("failed", "succeeded")]
    [string]$Result = "failed"
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

$key = az functionapp keys list --resource-group $rg --name $func --query functionKeys.default -o tsv
$sample = if ($Result -eq "failed") { "BuildSampleFailed.json" } else { "BuildSample.json" }

# Nytt event-id varje gång, annars tar duplicate detection bort upprepade anrop inom 10 minuter.
$body = Get-Content "$PSScriptRoot\..\samples\$sample" -Raw | ConvertFrom-Json
$body.id = [guid]::NewGuid().ToString()

Write-Host "Skickar $sample (första anropet kan ta några sekunder, Flex Consumption startar kallt)" -ForegroundColor Cyan
Invoke-RestMethod -Method Post -Uri "https://$funcHost/api/build-events" -Headers @{ "x-functions-key" = $key } -ContentType "application/json" -Body ($body | ConvertTo-Json -Depth 20)

foreach ($name in @("lamp", "audit")) {
    $c = az servicebus topic subscription show --resource-group $rg --namespace-name $sbNamespace --topic-name $topic --name $name --query countDetails -o json | ConvertFrom-Json
    Write-Host ("{0,-6} active: {1}  deadletter: {2}" -f $name, $c.activeMessageCount, $c.deadLetterMessageCount)
}
