using BuildNotifier.Domain.Abstract;
using BuildNotifier.Domain.Services;
using Microsoft.Extensions.DependencyInjection;

namespace BuildNotifier.Domain
{
    internal static class DomainExtensions
    {
        public static IServiceCollection AddAppDomain(this IServiceCollection services)
        {
            services.AddScoped<IDomainService, DomainService>();
            //TODO Add custom domain services here

            return services;
        }
    }
}
