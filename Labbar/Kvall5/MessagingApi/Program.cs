using System.Text.Json;
using Azure.Messaging.ServiceBus;

// =============================================================================
// MessagingApi - publicerar meddelanden till Service Bus-topicen "demo".
//
//   POST /messages            ett vanligt meddelande
//   POST /messages/duplicate  samma MessageId två gånger (duplicate detection tar bort ena)
//   POST /messages/poison     ett meddelande som Functionen avvisar (hamnar i dead-letter)
//
// Anslutningen kommer från ServiceBus__Connection (sätts av ./02-run-api.ps1).
// Ingen nyckel finns i appsettings.json.
// =============================================================================
var builder = WebApplication.CreateBuilder(args);

var connection = builder.Configuration["ServiceBus:Connection"]
    ?? throw new InvalidOperationException("ServiceBus__Connection saknas. Starta via ./02-run-api.ps1.");
var topic = builder.Configuration["ServiceBus:Topic"] ?? "demo";

// En klient och en sender för hela appens livstid (de är trådsäkra och dyra att skapa).
builder.Services.AddSingleton(new ServiceBusClient(connection));
builder.Services.AddSingleton(sp => sp.GetRequiredService<ServiceBusClient>().CreateSender(topic));

var app = builder.Build();

app.MapGet("/healthz", () => Results.Ok(new { status = "ok", topic }));

app.MapPost("/messages", async (SendRequest request, ServiceBusSender sender) =>
{
    var message = Build(request.Text, Guid.NewGuid().ToString());
    await sender.SendMessageAsync(message);
    return Results.Accepted(value: new { messageId = message.MessageId });
});

app.MapPost("/messages/duplicate", async (SendRequest request, ServiceBusSender sender) =>
{
    // Samma MessageId två gånger. Med duplicate detection på topicen levereras bara ett.
    var id = Guid.NewGuid().ToString();
    await sender.SendMessageAsync(Build(request.Text, id));
    await sender.SendMessageAsync(Build(request.Text, id));
    return Results.Accepted(value: new { messageId = id, sent = 2 });
});

app.MapPost("/messages/poison", async (ServiceBusSender sender) =>
{
    // Texten "poison" får Functionen att kasta fel vid varje försök.
    var message = Build("poison", Guid.NewGuid().ToString());
    await sender.SendMessageAsync(message);
    return Results.Accepted(value: new { messageId = message.MessageId });
});

app.Run();

static ServiceBusMessage Build(string text, string messageId)
{
    var body = JsonSerializer.Serialize(new { id = messageId, text, createdUtc = DateTime.UtcNow });
    return new ServiceBusMessage(body)
    {
        MessageId = messageId,   // duplicate detection går på MessageId
        ContentType = "application/json",
        Subject = "demo"
    };
}

record SendRequest(string Text);
