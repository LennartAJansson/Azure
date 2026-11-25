# =============================================================================
# Steg 2 - Koppla Functionen till Service Bus och publicera den
#
#   ./01-publish.ps1
#
# Hämtar Send-nyckeln (SAS) för topicen och sätter den som App Setting
# "ServiceBusConnection", samt topicens namn som "BuildFeedbackDestination".
# Publicerar sedan Functionen med Core Tools. Nyckeln sparas aldrig i en fil.
# =============================================================================
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

if (-not (Get-Command func -ErrorAction SilentlyContinue)) {
    throw "Azure Functions Core Tools saknas. Installera: winget install Microsoft.Azure.FunctionsCoreTools"
}

$conn = az servicebus topic authorization-rule keys list --resource-group $rg --namespace-name $sbNamespace --topic-name $topic --name send --query primaryConnectionString -o tsv
$conn = $conn -replace ';EntityPath=[^;]*', ''

az functionapp config appsettings set --resource-group $rg --name $func --settings "ServiceBusConnection=$conn" "BuildFeedbackDestination=$topic" -o none
Write-Host "App Settings satta (policy: send, topic: $topic)." -ForegroundColor Green

Push-Location "$PSScriptRoot\BuildFeedback.Function"
try { func azure functionapp publish $func }
finally { Pop-Location }

Write-Host ""
Write-Host "Nästa: ./02a-servicehook-manuell.ps1 (eller ./02b-servicehook-pat.ps1)" -ForegroundColor Yellow
