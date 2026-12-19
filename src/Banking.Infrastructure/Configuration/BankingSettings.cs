namespace Banking.Infrastructure.Configuration;

/// <summary>Configuració pròpia del prototip; les opcions HTTP i de registre les gestiona ASP.NET Core.</summary>
public sealed class BankingSettings
{
    public ConnectionStringSettings ConnectionStrings { get; set; } = new();
    public DatabaseSettings Database { get; set; } = new();
    public RedisSettings Redis { get; set; } = new();
    public RabbitMqOptions RabbitMq { get; set; } = new();
}
