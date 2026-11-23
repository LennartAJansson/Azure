# =============================================================================
# Steg 4 - Kör Functionen lokalt mot emulatorn
#
#   ./03-run-function.ps1
#
# Skapar local.settings.json första gången (emulatorns connection string och
# Azurite för AzureWebJobsStorage) och startar "func start". Kräver Azure
# Functions Core Tools (func) och att ./01-emulator.ps1 körs.
# =============================================================================
$ErrorActionPreference = "Stop"

if (-not (Get-Command func -ErrorAction SilentlyContinue)) {
    throw "Azure Functions Core Tools saknas. Installera: winget install Microsoft.Azure.FunctionsCoreTools"
}

$dir = "$PSScriptRoot\MessageFunctions"
if (-not (Test-Path "$dir\local.settings.json")) {
    Copy-Item "$dir\local.settings.json.example" "$dir\local.settings.json"
    Write-Host "Skapade local.settings.json från exemplet." -ForegroundColor Cyan
}

Set-Location $dir
func start
