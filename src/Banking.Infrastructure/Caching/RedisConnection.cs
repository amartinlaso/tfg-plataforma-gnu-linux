using StackExchange.Redis;

namespace Banking.Infrastructure.Caching;

/// <summary>Configura Redis amb terminis curts i sense acumular ordres desconnectades.</summary>
public static class RedisConnection
{
    /// <summary>Interpreta la connexió Redis sense exposar credencials en errors.</summary>
    public static ConfigurationOptions Configure(string connectionString)
    {
        ConfigurationOptions options;
        try { options = ConfigurationOptions.Parse(connectionString); }
        catch (ArgumentException)
        {
            // El parser pot incloure credencials al text de l’excepció.
            throw new InvalidOperationException("Redis:ConnectionString is invalid; check the external configuration.");
        }
        options.AbortOnConnectFail = false;
        options.ConnectRetry = 0;
        options.ConnectTimeout = 1000;
        options.AsyncTimeout = 1000;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        return options;
    }
}
