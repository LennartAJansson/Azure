namespace BuildNotifier.Domain.Abstract;

using System.Threading.Tasks;

using BuildNotifier.Contracts;

internal interface IBuildNotifyService
{
  Task NotifyAsync(FlasherNotification message);
}