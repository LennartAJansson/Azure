using Flasher.Application.Servicebus;
using Flasher.Infrastructure.Flasher;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHostedService<Worker>();
builder.Services.AddFlasher();
//builder.Services.AddRefitClient<IAzureDevops>((sp, settings) =>
//{
//  AzureDevopsConfiguration config = builder.Configuration.GetSection("AzureDevops").Get<AzureDevopsConfiguration>();

//  settings.HttpClient.BaseAddress = new Uri(config.BaseUrl);
//  settings.HttpClient.DefaultRequestHeaders.Add("Accept", "application/json");
//  settings.HttpClient.DefaultRequestHeaders.Add("User-Agent", "Flasher");
//  settings.HttpClient.DefaultRequestHeaders.Add("Authorization", $"Basic {Convert.ToBase64String(Encoding.ASCII.GetBytes(":" + config.PAT))}");
//});

IHost host = builder.Build();

host.Run();
