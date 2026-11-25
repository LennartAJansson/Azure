namespace BuildNotifier.Domain.Services;

using System.Threading.Tasks;

using BuildNotifier.Contracts;
using BuildNotifier.Domain.Abstract;
using BuildNotifier.Domain.Contracts;

internal sealed class DomainService(IBuildNotifyService service)
    : IDomainService
{
  public async Task NotifyAsync(BuildNotification notification)
  {
    FlasherNotification flasherNotification = new(notification.resource.buildNumber,
      notification.resource._links.web.href, //TODO Shorten this URL
      notification.resource.status,
      notification.resource.result,
      notification.resource.finishTime,
      notification.resource.sourceBranch,
      notification.resource.sourceVersion,
      notification.resource.repository.id,
      notification.resource.repository.name);

    await service.NotifyAsync(flasherNotification);
  }

  public Task NotifyAsync(string v)
  {
    throw new NotImplementedException();
  }
}
