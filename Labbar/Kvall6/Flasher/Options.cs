using System.ComponentModel.DataAnnotations;

namespace Flasher;

internal sealed class ServiceBusOptions : IValidatableObject
{
  public const string SectionName = "ServiceBus";

  /// <summary>Connection string med Listen-rättighet. Sätts via user-secrets eller miljövariabel, aldrig i filen.</summary>
  [Required]
  public string ConnectionString { get; init; } = "";

  /// <summary>Kö att läsa från. Lämna tom om Topic och Subscription används.</summary>
  public string? Queue { get; init; }

  public string? Topic { get; init; }

  public string? Subscription { get; init; }

  /// <summary>Använd AMQP över WebSockets (port 443). Behövs om nätverket blockerar port 5671.</summary>
  public bool UseWebSockets { get; init; }

  public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
  {
    bool hasQueue = !string.IsNullOrWhiteSpace(Queue);
    bool hasTopic = !string.IsNullOrWhiteSpace(Topic) && !string.IsNullOrWhiteSpace(Subscription);

    if (hasQueue == hasTopic)
    {
      yield return new ValidationResult(
        "Ange antingen ServiceBus:Queue eller både ServiceBus:Topic och ServiceBus:Subscription.",
        [nameof(Queue), nameof(Topic), nameof(Subscription)]);
    }
  }
}

internal sealed class FlasherOptions
{
  public const string SectionName = "Flasher";

  /// <summary>GPIO-pinne (BCM-numrering) som styr lampan eller reläet till saftblandaren.</summary>
  [Range(0, 27)]
  public int GpioPin { get; init; } = 26;

  /// <summary>
  /// GPIO-chip för libgpiod. Lämna tomt för att låta biblioteket välja. På Raspberry Pi 5 ligger pinnarna på RP1-chippet:
  /// kör <c>gpiodetect</c> och använd numret på raden med pinctrl-rp1 (4 på bookworm, ofta 0 på trixie).
  /// </summary>
  public int? GpioChip { get; init; }

  /// <summary>Sätt till true för reläbrädor som slår till när pinnen är låg (vanligt). Utgången är då hög när blandaren är av.</summary>
  public bool ActiveLow { get; init; }
}
