namespace BuildNotifier.Infrastructure.Servicebus;

using BuildNotifier.Domain.Abstract;

internal static class ServicebusExtensions
{
  public static IServiceCollection AddServicebus(this IServiceCollection services)
  {
    _ = services.AddScoped<IBuildNotifyService, BuildNotifyService>();

    return services;
  }
}
