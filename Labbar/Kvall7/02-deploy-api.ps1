# =============================================================================
# Steg 4 - Bygg och deploya TelemetryApi (Release -> zip -> App Service)
#
#   ./02-deploy-api.ps1
#
# Misslyckas bygget deployas ingenting.
# =============================================================================
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

$proj = "$PSScriptRoot\TelemetryApi\TelemetryApi.csproj"
$publishDir = "$PSScriptRoot\publish-api"
$zip = "$PSScriptRoot\api.zip"

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }

dotnet build $proj -c Release
dotnet publish $proj -c Release --no-build -o $publishDir
Compress-Archive -Path "$publishDir\*" -DestinationPath $zip -Force

az webapp deploy --resource-group $rg --name $app --src-path $zip --type zip

Write-Host ""
Write-Host "https://$appHost/healthz" -ForegroundColor Green
Write-Host "https://$appHost/api/telemetry/latest" -ForegroundColor Green
Write-Host "https://$appHost/scalar" -ForegroundColor Green
