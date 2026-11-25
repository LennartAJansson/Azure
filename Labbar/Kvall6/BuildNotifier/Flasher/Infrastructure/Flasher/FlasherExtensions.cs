namespace Flasher.Infrastructure.Flasher;

using global::Flasher.Domain.Abstract;

public static class FlasherExtensions
{
  public static IServiceCollection AddFlasher(this IServiceCollection services)
  {
    _ = services.AddTransient<IFlasherService, FlasherService>();

    return services;
  }
}
