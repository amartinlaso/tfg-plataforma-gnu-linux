namespace Banking.Infrastructure.Configuration;

/// <summary>Activació, connexió i caducitat de la memòria cau Redis.</summary>
public sealed class RedisSettings
{
    public bool Enabled { get; set; }
    /// <summary>TTL de productes i llista en segons; 300 per defecte i positiu amb Redis habilitat.</summary>
    public int CacheTtlSeconds { get; set; } = 300;
    public string ConnectionString { get; set; } = "";
}
