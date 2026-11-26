# =============================================================================
# Steg 6 - Sensorsimulator med felinjektion
#
#   ./05-simulate.ps1                          # ren ström: 1 värde var 2:a sekund
#   ./05-simulate.ps1 -DuplicateRate 0.2       # 20 % skickas två gånger
#   ./05-simulate.ps1 -MissingRate 0.1         # 10 % av seq hoppas över (luckor)
#   ./05-simulate.ps1 -InvalidRate 0.1         # 10 % har orimliga värden (ska avvisas)
#   ./05-simulate.ps1 -ReorderRate 0.2         # 20 % skickas i fel ordning
#   ./05-simulate.ps1 -NoMeasuredAt            # utan tidsstämpel (servern sätter tiden)
#   ./05-simulate.ps1 -Count 500 -IntervalSeconds 0.2   # snabb burst
#   ./05-simulate.ps1 -Chaos                   # allt på en gång
#
# Samma kontrakt som ESP32:n (KONTRAKT.md). Enhetsnyckeln hämtas från Function Appen
# i Azure, så den behöver inte skrivas in. Lokalt (Core Tools):
#   ./05-simulate.ps1 -IngestUrl http://localhost:7071/api/ingest -DeviceKey lokal-testnyckel
#
# Vad som ska hända (kolla med ./06-status.ps1 och i klienten):
#   dubbletter -> 202 men bara EN rad i databasen och EN punkt i grafen
#   luckor     -> inget fel, grafen ritar det som finns
#   orimliga   -> 422 (avvisas, når aldrig databasen)
#   fel ordning -> grafen sorteras på mättid
# =============================================================================
param(
    [string]$DeviceId = "sim-01",
    [int]$Count = 0,                      # 0 = kör tills Ctrl+C
    [double]$IntervalSeconds = 2,
    [double]$DuplicateRate = 0,
    [double]$MissingRate = 0,
    [double]$InvalidRate = 0,
    [double]$ReorderRate = 0,
    [switch]$NoMeasuredAt,
    [switch]$Chaos,
    [long]$StartSeq = 0,                  # 0 = börja på nuvarande tid i sekunder (aldrig samma seq två körningar)
    [string]$IngestUrl,
    [string]$DeviceKey
)

$ErrorActionPreference = "Stop"

if ($Chaos) {
    $DuplicateRate = [Math]::Max($DuplicateRate, 0.2)
    $MissingRate = [Math]::Max($MissingRate, 0.1)
    $InvalidRate = [Math]::Max($InvalidRate, 0.1)
    $ReorderRate = [Math]::Max($ReorderRate, 0.2)
}

if (-not $IngestUrl -or -not $DeviceKey) {
    . "$PSScriptRoot\lab-vars.ps1"
    if (-not $IngestUrl) { $IngestUrl = $ingestUrl }
    if (-not $DeviceKey) {
        $DeviceKey = az functionapp config appsettings list --resource-group $rg --name $func --query "[?name=='DeviceKeys'].value | [0]" -o tsv
    }
}
if (-not $IngestUrl -or -not $DeviceKey) { throw "Saknar IngestUrl/DeviceKey. Kör 01-deploy-functions.ps1 först." }

# Sensorn får aldrig återanvända en seq (ESP32:n reserverar block i NVS). Simulatorn gör likadant
# genom att utgå från klockan, så att en ny körning inte krockar med en gammal.
$seq = if ($StartSeq -gt 0) { $StartSeq } else { [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() }

$headers = @{ "x-device-key" = $DeviceKey }
$rng = [System.Random]::new()
$stats = [ordered]@{ Sent = 0; Accepted = 0; Duplicates = 0; Gaps = 0; Invalid = 0; Rejected = 0; Reordered = 0; Retries = 0; Failed = 0 }

# Mjuk slumpvandring runt rimliga värden - ser ut som en riktig sensor i grafen.
$temp = 21.0; $pressure = 1013.0; $humidity = 45.0

function Send-Reading([hashtable]$Body, [string]$Label) {
    $json = $Body | ConvertTo-Json -Compress
    for ($attempt = 1; $attempt -le 4; $attempt++) {
        try {
            $r = Invoke-WebRequest -Uri $IngestUrl -Method Post -Headers $headers -ContentType "application/json" `
                -Body $json -SkipHttpErrorCheck -TimeoutSec 30
            $code = [int]$r.StatusCode
        }
        catch { $code = 0 }

        $script:stats.Sent++
        # Tillfälliga fel (kontraktet): försök igen med SAMMA seq - det är därför idempotensen finns.
        if ($code -eq 0 -or $code -eq 408 -or $code -eq 429 -or $code -ge 500) {
            $script:stats.Retries++
            Write-Host ("{0,-9} seq {1} -> {2} (försök {3}, väntar)" -f $Label, $Body.seq, $code, $attempt) -ForegroundColor DarkYellow
            Start-Sleep -Seconds ([Math]::Min(8, [Math]::Pow(2, $attempt - 1)))
            continue
        }
        if ($code -ge 200 -and $code -lt 300 -or $code -eq 409) {
            $script:stats.Accepted++
            Write-Host ("{0,-9} seq {1} -> {2}" -f $Label, $Body.seq, $code) -ForegroundColor Green
        }
        else {
            $script:stats.Rejected++
            Write-Host ("{0,-9} seq {1} -> {2}  {3}" -f $Label, $Body.seq, $code, $r.Content) -ForegroundColor Yellow
        }
        return $code
    }
    $script:stats.Failed++
    Write-Host "$Label seq $($Body.seq) gav upp efter 4 försök." -ForegroundColor Red
    return 0
}

Write-Host "Skickar som '$DeviceId' till $IngestUrl, start-seq $seq. Ctrl+C avslutar." -ForegroundColor Cyan
$held = $null     # ett värde som hålls tillbaka för att skickas i fel ordning
$i = 0
try {
    while ($Count -le 0 -or $i -lt $Count) {
        $i++

        # Lucka: seq förbrukas men skickas aldrig (sensorn startade om / paketet tappades).
        if ($rng.NextDouble() -lt $MissingRate) {
            $seq++; $stats.Gaps++
            Write-Host ("{0,-9} seq {1} (skickas aldrig)" -f "LUCKA", ($seq - 1)) -ForegroundColor DarkGray
            Start-Sleep -Milliseconds ([int]($IntervalSeconds * 1000))
            continue
        }

        $temp = [Math]::Round([Math]::Max(-10, [Math]::Min(40, $temp + ($rng.NextDouble() - 0.5) * 0.4)), 2)
        $pressure = [Math]::Round([Math]::Max(960, [Math]::Min(1050, $pressure + ($rng.NextDouble() - 0.5) * 0.6)), 2)
        $humidity = [Math]::Round([Math]::Max(10, [Math]::Min(95, $humidity + ($rng.NextDouble() - 0.5) * 1.0)), 2)

        $body = [ordered]@{
            schemaVersion = 1
            deviceId      = $DeviceId
            seq           = $seq
            temperatureC  = $temp
            pressureHpa   = $pressure
            humidityPct   = $humidity
        }
        if (-not $NoMeasuredAt) { $body.measuredAt = [DateTimeOffset]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ") }
        $seq++

        $label = "OK"
        if ($rng.NextDouble() -lt $InvalidRate) {
            # Orimligt värde. Servern ska svara 422 och aldrig skicka det vidare.
            $body.temperatureC = 400
            $label = "ORIMLIGT"; $stats.Invalid++
        }

        if ($rng.NextDouble() -lt $ReorderRate -and $null -eq $held) {
            # Håll tillbaka detta värde och skicka det efter nästa.
            $held = $body
            Write-Host ("{0,-9} seq {1} (hålls tillbaka)" -f "FEL ORDN", $body.seq) -ForegroundColor DarkGray
        }
        else {
            [void](Send-Reading $body $label)
            if ($null -ne $held) {
                [void](Send-Reading $held "FÖRSENAD"); $stats.Reordered++; $held = $null
            }
            if ($label -eq "OK" -and $rng.NextDouble() -lt $DuplicateRate) {
                # Samma meddelande en gång till (nätverksomförsök). Ska ge 202 men INTE en ny rad.
                [void](Send-Reading $body "DUBBLETT"); $stats.Duplicates++
            }
        }

        Start-Sleep -Milliseconds ([int]($IntervalSeconds * 1000))
    }
}
finally {
    if ($null -ne $held) { [void](Send-Reading $held "FÖRSENAD"); $stats.Reordered++ }
    Write-Host ""
    Write-Host "Sammanfattning:" -ForegroundColor Cyan
    $stats.GetEnumerator() | ForEach-Object { Write-Host ("  {0,-11} {1}" -f $_.Key, $_.Value) }
    Write-Host "Förväntat antal NYA rader i databasen = unika, giltiga seq som skickades (dubbletter räknas inte)." -ForegroundColor Yellow
}
