# =============================================================================
# Steg 7 - Exportera en befintlig miljö till Bicep
#
#   ./05-export.ps1                                  # miljön som 00-start.ps1 skapade (lab-vars.ps1)
#   ./05-export.ps1 -ResourceGroup <annan grupp>     # en miljö som någon byggt för hand
#
# Listar resurserna, kör az group export och dekompilerar till Bicep.
# Varningar om undertyper under Microsoft.Web/sites är normala.
# Hemligheter exporteras inte. Mappen export\ är gitignorerad.
# =============================================================================
param(
    [string]$ResourceGroup
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $false   # export ger varningar som inte ska stoppa skriptet

if (-not $ResourceGroup) {
    . "$PSScriptRoot\lab-vars.ps1"
    $ResourceGroup = $rg
}

$out = Join-Path $PSScriptRoot "export"
New-Item -ItemType Directory -Force $out | Out-Null

Write-Host "Resurser i ${ResourceGroup}:" -ForegroundColor Cyan
az resource list --resource-group $ResourceGroup --output table

Write-Host ""
Write-Host "Exporterar..." -ForegroundColor Cyan
az group export --name $ResourceGroup > "$out\export.json"

Write-Host "Typer i exporten:" -ForegroundColor Cyan
(Get-Content "$out\export.json" -Raw | ConvertFrom-Json).resources | Select-Object type, name | Format-Table -AutoSize

Write-Host "Dekompilerar till Bicep..." -ForegroundColor Cyan
az bicep decompile --file "$out\export.json"

Write-Host ""
Write-Host "Klart: $out\export.bicep" -ForegroundColor Green
Write-Host "Städa bort deployments, hostNameBindings, networkrulesets och standardvärden."
Write-Host "Jämför mot miljön: az deployment group what-if --resource-group $ResourceGroup --template-file $out\export.bicep"
