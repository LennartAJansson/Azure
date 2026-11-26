using Scalar.AspNetCore;
using TelemetryApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSingleton<TelemetryRepository>();

// I Azure sköter App Service CORS (appservice.bicep). Lokalt behövs det här.
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
        p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));
}

var app = builder.Build();

if (app.Environment.IsDevelopment()) app.UseCors();

// OpenAPI och Scalar är på lokalt och i labben (OpenApi__Enabled=true sätts i main.bicep).
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" })).ExcludeFromDescription();
app.MapTelemetryEndpoints();

app.Run();
