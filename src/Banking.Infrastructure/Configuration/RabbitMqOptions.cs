namespace Banking.Infrastructure.Configuration;

/// <summary>Activació de publicació i consum, connexió al broker, cua i demora de simulació.</summary>
public sealed class RabbitMqOptions
{
    public bool Enabled { get; set; }
    public bool ConsumerEnabled { get; set; } = true;
    public string Uri { get; set; } = "";
    public string Queue { get; set; } = "banking.product-information.v1";
    // Només laboratori: demora per observar missatges sense ACK i provar la reentrega.
    public int ProcessingDelaySeconds { get; set; }
}
