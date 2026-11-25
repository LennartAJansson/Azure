using BuildNotifier.Application.Endpoints;
using BuildNotifier.Domain;
using BuildNotifier.Infrastructure.Servicebus;

using Common.K8s.Api;
using Common.K8s.Application;

using Scalar.AspNetCore;


WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddCommonK8sApi();
builder.AddCommonK8sApplication(typeof(Program));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

builder.Services.AddAppDomain();
builder.Services.AddServicebus();

WebApplication app = builder.Build();

app.UseCommonK8sApi();

if (app.Environment.IsDevelopment())
{
}
_ = app.MapOpenApi();
_ = app.MapScalarApiReference();

app.UseAppEndpoints();

app.Run();
