namespace Flasher.Domain.Services;

using Flasher.Domain.Abstract;

internal sealed class DomainService(ILogger<DomainService> logger, IFlasherService service)
    : IDomainService
{
}
