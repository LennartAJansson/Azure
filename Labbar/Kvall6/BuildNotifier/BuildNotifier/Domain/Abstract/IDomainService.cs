namespace BuildNotifier.Domain.Abstract;

using System.Threading.Tasks;

using BuildNotifier.Domain.Contracts;

internal interface IDomainService
{
  Task NotifyAsync(BuildNotification notification);
}
