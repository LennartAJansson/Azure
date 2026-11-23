# =============================================================================
# Steg 2 - Starta Service Bus-emulatorn och Azurite lokalt (Docker)
#
#   ./01-emulator.ps1          starta
#   ./01-emulator.ps1 -Down    stoppa och ta bort
#
# Emulatorn läser topic "demo" och subscription "consumer" ur emulator-config.json
# (samma namn som i molnet). Den behöver en SQL-container och ett lösenord - det
# slumpas fram första gången och sparas i .env (som inte checkas in).
# OBS: emulatorn fungerar inte med den fristående Service Bus Explorer. Titta på
# loggarna lokalt och använd Explorer mot molnet (steg 8).
# =============================================================================
param([switch]$Down)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if ($Down) {
    docker compose down -v
    return
}

if (-not (Test-Path ".env")) {
    $chars = (48..57) + (65..90) + (97..122) | ForEach-Object { [char]$_ }
    $pw = "Az1!" + (-join ($chars | Get-Random -Count 16))
    Set-Content -Path ".env" -Encoding ascii -Value @(
        "ACCEPT_EULA=Y"
        "SQL_PASSWORD=$pw"
        "SQL_WAIT_INTERVAL=15"
    )
    Write-Host "Skapade .env med ett slumpat lösenord åt SQL-containern." -ForegroundColor Cyan
}

docker compose up -d
if ($LASTEXITCODE -ne 0) { throw "docker compose misslyckades - kör Docker Desktop?" }

Write-Host "Väntar på emulatorn (health check på port 5300)..." -ForegroundColor Cyan
$ok = $false
foreach ($i in 1..45) {
    try {
        Invoke-RestMethod -Uri "http://localhost:5300/health" -TimeoutSec 2 | Out-Null
        $ok = $true
        break
    }
    catch { Start-Sleep -Seconds 2 }
}
if (-not $ok) { throw "Emulatorn svarar inte. Titta: docker compose logs emulator" }

Write-Host ""
Write-Host "Emulatorn kör. Connection string (lokal, ingen hemlighet):" -ForegroundColor Green
Write-Host "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;"
