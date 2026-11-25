namespace TestGPIO;

using System.Device.Gpio;

public class Worker : BackgroundService
{
  private readonly ILogger<Worker> _logger;

  public Worker(ILogger<Worker> logger)
  {
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    int pin = 26;
    GpioController controller = new();
    GpioPin gpioPin = controller.OpenPin(pin, PinMode.Output);

    while (!stoppingToken.IsCancellationRequested)
    {
      gpioPin.Write(PinValue.High);
      await Task.Delay(5000, stoppingToken);
      gpioPin.Write(PinValue.Low);
      await Task.Delay(5000, stoppingToken);
    }
  }
}
