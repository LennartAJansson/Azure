namespace BuildNotifier.Application.Endpoints;

using System.Text.Json;

using BuildNotifier.Domain.Abstract;
using BuildNotifier.Domain.Contracts;

using Microsoft.AspNetCore.Mvc;

internal static class EndpointExtension
{
  internal static IEndpointRouteBuilder UseAppEndpoints(this IEndpointRouteBuilder builder)
  {
    RouteGroupBuilder group = builder.MapGroup("/DevopsBuilds")
              .WithTags("DevopsBuilds");

    _ = group.MapPost("/notify", async ([FromBody] BuildNotification build, IDomainService service) =>
    {
      string json = JsonSerializer.Serialize(build);
      await service.NotifyAsync(build);

      return Results.Ok();
    });

    return builder;
  }
}
