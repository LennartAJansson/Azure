namespace Flasher.Domain.Abstract;

using System.Threading.Tasks;

internal interface IFlasherService
{
  Task FlashOn();
  Task FlashOff();
}