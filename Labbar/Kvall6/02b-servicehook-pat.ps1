# =============================================================================
# Steg 3 (alternativ) - Skapa Service Hooken med Azure DevOps REST API och en PAT
#
#   ./02b-servicehook-pat.ps1 -Organization <org> -Project <projekt>
#
# Organization är delen efter dev.azure.com/ i adressen.
#
# PAT (Personal Access Token) skapas i Azure DevOps: User settings > Personal access
# tokens > New Token. Välj kort giltighetstid och Custom defined scopes:
#   - Service Hooks: Read, write, & manage
#   - Project and Team: Read          (för att slå upp projektets id)
# Token visas bara en gång. Skriptet frågar efter den och sparar den aldrig.
# Får du 401: kontrollera scopes och att organisationen tillåter PAT.
#
# Återkalla PAT:en (Revoke) när ni är klara.
# =============================================================================
param(
    [Parameter(Mandatory)][string]$Organization,
    [Parameter(Mandatory)][string]$Project
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

$secure = Read-Host "Klistra in PAT" -AsSecureString
$pat = [System.Net.NetworkCredential]::new("", $secure).Password
$headers = @{ Authorization = "Basic " + [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes(":$pat")) }
$base = "https://dev.azure.com/$Organization"

$projectId = (Invoke-RestMethod -Uri "$base/_apis/projects/$([uri]::EscapeDataString($Project))?api-version=7.1" -Headers $headers).id

$key = az functionapp keys list --resource-group $rg --name $func --query functionKeys.default -o tsv

$body = @{
    publisherId      = "tfs"
    eventType        = "build.complete"
    resourceVersion  = "1.0"
    consumerId       = "webHooks"
    consumerActionId = "httpRequest"
    publisherInputs  = @{ projectId = $projectId }
    consumerInputs   = @{
        url                    = "https://$funcHost/api/build-events"
        httpHeaders            = "x-functions-key:$key"
        resourceDetailsToSend  = "all"
        messagesToSend         = "none"
        detailedMessagesToSend = "none"
    }
} | ConvertTo-Json -Depth 5

$hook = Invoke-RestMethod -Method Post -Uri "$base/_apis/hooks/subscriptions?api-version=7.1" -Headers $headers -ContentType "application/json" -Body $body
$pat = $null

Write-Host "Service Hook skapad: $($hook.id)" -ForegroundColor Green
Write-Host "Testa i Azure DevOps: Project settings > Service hooks > Test."
Write-Host "Ta bort den senare i samma vy, och återkalla PAT:en under User settings > Personal access tokens."
