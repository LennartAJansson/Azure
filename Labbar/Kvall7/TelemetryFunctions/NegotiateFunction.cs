using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.SignalRService;

namespace TelemetryFunctions;

/// <summary>
/// POST /api/negotiate - klientens första anrop. Svaret innehåller SignalR Services url och en
/// kortlivad token, så att webbläsaren kan ansluta direkt till SignalR Service (inte via funktionen).
/// SignalR-klienten bygger adressen {bas}/negotiate själv; bas = .../api.
/// Anonym: det här är bara en biljett för att LYSSNA på mätvärden. Kväll 8 lägger på inloggning.
/// </summary>
public sealed class NegotiateFunction
{
    [Function("negotiate")]
    public IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "negotiate")] HttpRequest req,
        [SignalRConnectionInfoInput(HubName = "telemetry", ConnectionStringSetting = "AzureSignalRConnectionString")] string connectionInfo)
    {
        return new ContentResult
        {
            Content = connectionInfo,
            ContentType = "application/json",
            StatusCode = StatusCodes.Status200OK,
        };
    }
}
