# =============================================================================
# Steg 8 - Connection string till Service Bus Explorer (Manage-policyn)
#
#   ./05-explorer.ps1
#
# Hämtar connection stringen för policyn "explorer" (Manage) och lägger den i
# urklippet. Skrivs inte ut och sparas inte. I Explorer: File -> Connect ->
# Enter connection string manually -> klistra in.
#
# Installera Explorer (en gång):
#   winget install --id paolosalvatori.ServiceBusExplorer.Preview --exact
# =============================================================================
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

$conn = az servicebus namespace authorization-rule keys list `
    --resource-group $rg --namespace-name $sbNamespace `
    --name explorer --query primaryConnectionString -o tsv

Set-Clipboard -Value $conn
Write-Host "Connection string (policy: explorer, Manage) ligger i urklippet." -ForegroundColor Green
Write-Host "Namespace: $sbFqdn   Topic: $topic   Subscription: $subscription" -ForegroundColor Cyan
Kör kommandot: servicebusexplorer
