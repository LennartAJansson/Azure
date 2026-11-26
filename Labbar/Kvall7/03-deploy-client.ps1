# =============================================================================
# Steg 5 - Bygg och deploya Angular-klienten till Static Web Apps
#
#   ./03-deploy-client.ps1
#
# Kör npm ci, enhetstester och bygge. Skriver sedan config.json i utmappen (inte i
# källkoden) med API-adressen och SignalR-adressen, hämtar deployment token från
# Azure (sparas aldrig i fil) och deployar med Static Web Apps CLI.
# =============================================================================
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

$client = "$PSScriptRoot\TelemetryClient"
$dist = "$client\dist\TelemetryClient\browser"

Push-Location $client
try {
    npm ci --ignore-scripts
    npm test -- --watch=false
    npm run build
}
finally { Pop-Location }

if (-not (Test-Path "$dist\index.html")) { throw "Inget bygge i $dist." }

# Runtime-konfiguration: samma bygge i alla miljöer, bara config.json skiljer.
@{ apiBaseUrl = "https://$appHost"; hubUrl = "https://$funcHost/api" } | ConvertTo-Json | Set-Content -Path "$dist\config.json" -Encoding utf8NoBOM
Write-Host "API:    https://$appHost" -ForegroundColor Cyan
Write-Host "SignalR negotiate: https://$funcHost/api/negotiate" -ForegroundColor Cyan

$token = az staticwebapp secrets list --name $swa --resource-group $rg --query properties.apiKey -o tsv
if (-not $token) { throw "Tomt deployment token." }

# Token via miljövariabel så att den inte syns i processlistan.
$env:SWA_CLI_DEPLOYMENT_TOKEN = $token
$env:npm_config_ignore_scripts = "true"
try { npx --yes @azure/static-web-apps-cli deploy $dist --env production }
finally {
    Remove-Item Env:\SWA_CLI_DEPLOYMENT_TOKEN -ErrorAction SilentlyContinue
    Remove-Item Env:\npm_config_ignore_scripts -ErrorAction SilentlyContinue
}

Write-Host ""
Write-Host "https://$swaHost" -ForegroundColor Green
