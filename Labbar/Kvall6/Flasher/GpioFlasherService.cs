using System.Device.Gpio;

using Microsoft.Extensions.Options;

namespace Flasher;

/// <summary>
/// Styr en GPIO-utgång på Raspberry Pi. Utgången är i läget "av" vid start och när tjänsten stoppas,
/// även för reläbrädor som är active-low.
/// </summary>
internal sealed class GpioFlasherService : IFlasherService, IDisposable
{
  private readonly GpioController _controller = new();
  private readonly int _pin;
  private readonly PinValue _on;
  private readonly PinValue _off;

  public GpioFlasherService(IOptions<FlasherOptions> options)
  {
    _pin = options.Value.GpioPin;
    _on = options.Value.ActiveLow ? PinValue.Low : PinValue.High;
    _off = options.Value.ActiveLow ? PinValue.High : PinValue.Low;

    _controller.OpenPin(_pin, PinMode.Output, _off);
  }

  public void TurnOn() => _controller.Write(_pin, _on);

  public void TurnOff() => _controller.Write(_pin, _off);

  public void Dispose()
  {
    _controller.Write(_pin, _off);
    _controller.Dispose();
  }
}
