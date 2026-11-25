namespace Flasher.Infrastructure.Flasher;

using System.Device.Gpio;
using System.Threading.Tasks;

using global::Flasher.Domain.Abstract;


internal sealed class FlasherService
  : IFlasherService
{
  private readonly ILogger<FlasherService> logger;
  private readonly int pin = 26;
  private readonly GpioController controller = new();
  private readonly GpioPin gpioPin;

  public FlasherService(ILogger<FlasherService> logger)
  {
    gpioPin = controller.OpenPin(pin, PinMode.Output);
    this.logger = logger;
  }

  public Task FlashOff()
  {
    gpioPin.Write(PinValue.Low);

    return Task.CompletedTask;
  }

  public Task FlashOn()
  {
    gpioPin.Write(PinValue.High);

    return Task.CompletedTask;
  }
}
