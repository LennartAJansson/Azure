# =============================================================================
# Steg 2 - Skapa tabellen och databasanvändarna
#
#   ./00b-create-db-users.ps1
#
# 1. Kör sql\schema.sql (tabellen Telemetry med unikt index på DeviceId + Seq).
# 2. Skapar en användare per Managed Identity - ingen får mer än den behöver:
#      API:t (webbappen)       -> db_datareader            (läser bara)
#      Function App (consumer) -> db_datareader + db_datawriter  (läser och skriver)
# Kan köras om utan fel.
#
# Kräver sqlcmd (go-sqlcmd):  winget install sqlcmd
# =============================================================================
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\lab-vars.ps1"

$users = @"
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$app')
    CREATE USER [$app] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [$app];

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$func')
    CREATE USER [$func] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [$func];
ALTER ROLE db_datawriter ADD MEMBER [$func];
"@

Write-Host "Databas: $sqlFqdn/$db" -ForegroundColor Cyan

# Det finns två olika "sqlcmd": go-sqlcmd (version 1.x, behövs) och den gamla ODBC-varianten (16.x).
# Den gamla kan ligga först i PATH och känner inte igen --authentication-method. Välj rätt exe här.
$sqlcmdExe = Get-Command sqlcmd -All -ErrorAction SilentlyContinue |
    Where-Object { $_.Version.Major -eq 1 } | Select-Object -First 1 -ExpandProperty Source

if (-not $sqlcmdExe) {
    Write-Host "Ingen go-sqlcmd (version 1.x) hittades." -ForegroundColor Red
    Write-Host "Installera:  winget install sqlcmd   - öppna sedan en NY terminal." -ForegroundColor Yellow
    Write-Host "Kontrollera: sqlcmd --version  (ska skriva ut ett versionsnummer)  och  Get-Command sqlcmd -All" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Alternativ: kör i VS Code (mssql-tillägget) eller SSMS, inloggad med Entra ID mot $sqlFqdn / $db :" -ForegroundColor Yellow
    Write-Host "  1. Filen sql\schema.sql" -ForegroundColor Yellow
    Write-Host "  2. Denna SQL:" -ForegroundColor Yellow
    Write-Host $users -ForegroundColor Yellow
    exit 1
}

& $sqlcmdExe -S $sqlFqdn -d $db --authentication-method ActiveDirectoryDefault -i "$PSScriptRoot\sql\schema.sql"
if ($LASTEXITCODE -ne 0) { throw "Schemat kunde inte skapas." }
Write-Host "Tabellen Telemetry klar." -ForegroundColor Green

Write-Host $users -ForegroundColor Yellow
& $sqlcmdExe -S $sqlFqdn -d $db --authentication-method ActiveDirectoryDefault -Q $users
if ($LASTEXITCODE -ne 0) { throw "Användarna kunde inte skapas." }
Write-Host "Användarna skapade: $app (läs), $func (läs + skriv)." -ForegroundColor Green
