# Ersätter testnats.ps1: skickar ett testvärde två gånger (samma seq) mot ingest-endpointen.
# Förväntat: båda anropen ger 202. Det andra är en dubblett som mottagaren ska hantera tyst.
# Läser INGEST_URL och DEVICE_KEY ur .env (samma fil som firmware använder).
param(
    [string]$EnvFile = (Join-Path $PSScriptRoot ".env")
)

$settings = @{}
Get-Content $EnvFile -Encoding utf8 | ForEach-Object {
    if ($_ -match '^\s*([A-Z_0-9]+)\s*=\s*(.*)$' -and -not $_.TrimStart().StartsWith('#')) {
        $settings[$Matches[1]] = $Matches[2].Trim().Trim('"').Trim("'")
    }
}
foreach ($key in 'INGEST_URL', 'DEVICE_KEY') {
    if (-not $settings.ContainsKey($key)) { throw "$key saknas i $EnvFile" }
}

# Hög seq och eget deviceId så att testet inte krockar med den riktiga enhetens värden.
$body = @{
    schemaVersion = 1
    deviceId      = 'esp32-TEST'
    seq           = 4000000000 + (Get-Random -Maximum 1000000)
    measuredAt    = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    temperatureC  = 21.5
    pressureHpa   = 1013.2
    humidityPct   = 45.0
} | ConvertTo-Json -Compress

foreach ($attempt in 1..2) {
    $response = Invoke-WebRequest -Uri $settings.INGEST_URL -Method Post -Body $body `
        -ContentType 'application/json' -Headers @{ 'x-device-key' = $settings.DEVICE_KEY } `
        -SkipHttpErrorCheck
    Write-Host "Försök ${attempt}: HTTP $($response.StatusCode)  $body"
}
