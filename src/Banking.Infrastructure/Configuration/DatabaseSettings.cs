namespace Banking.Infrastructure.Configuration;

/// <summary>Activació i preparació del catàleg SQL abans d’obrir HTTP.</summary>
public sealed class DatabaseSettings
{
    public bool Enabled { get; set; } = true;
    public bool RecreateOnStartup { get; set; }
    public int SeedProductCount { get; set; } = 20;
}
