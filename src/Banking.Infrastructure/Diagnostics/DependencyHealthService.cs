using Banking.Infrastructure.Caching;
using Banking.Infrastructure.Configuration;
using Banking.Infrastructure.Messaging;
using Banking.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Banking.Infrastructure.Diagnostics;

/// <summary>Comprova les dependències tècniques sense modificar dades ni publicar missatges.</summary>
public sealed class DependencyHealthService(
    IServiceScopeFactory scopeFactory,
    IOptions<BankingSettings> options,
    ILogger<DependencyHealthService> logger)
{
    /// <summary>Consulta els serveis en paral·lel i sol·licita cancel·lació als tres segons.</summary>
    public async Task<IReadOnlyDictionary<string, string>> CheckAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var sql = RunProbeAsync(CheckSqlAsync, settings.Database.Enabled, "sql", cancellationToken);
        var redis = RunProbeAsync(CheckRedisAsync, settings.Redis.Enabled, "redis", cancellationToken);
        var rabbit = RunProbeAsync(CheckRabbitMqAsync, settings.RabbitMq.Enabled, "rabbitMq", cancellationToken);
        await Task.WhenAll(sql, redis, rabbit);
        var dependencies = new Dictionary<string, string>
        {
            ["sql"] = await sql, ["redis"] = await redis, ["rabbitMq"] = await rabbit
        };
        return dependencies;
    }

    /// <summary>Consulta el catàleg amb un context propi, sense crear ni modificar dades.</summary>
    private async Task CheckSqlAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        await database.CheckCatalogAsync(cancellationToken);
    }

    /// <summary>Executa PING amb una connexió temporal independent de la memòria cau.</summary>
    private async Task CheckRedisAsync(CancellationToken cancellationToken)
    {
        using var connection = await ConnectionMultiplexer.ConnectAsync(
            RedisConnection.Configure(options.Value.Redis.ConnectionString));
        cancellationToken.ThrowIfCancellationRequested();
        await connection.GetDatabase().PingAsync();
    }

    /// <summary>Obre i tanca una connexió al broker sense declarar cues ni publicar.</summary>
    private async Task CheckRabbitMqAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var topology = scope.ServiceProvider.GetRequiredService<RabbitMqTopology>();
        using var connection = await topology.ConnectAsync(cancellationToken);
        await connection.CloseAsync();
    }

    /// <summary>Comprova activació, sol·licita cancel·lació i tradueix errors a un estat.</summary>
    private async Task<string> RunProbeAsync(Func<CancellationToken, Task> probe, bool enabled,
        string service, CancellationToken cancellationToken)
    {
        if (!enabled) return "disabled";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // Cancel·lació cooperativa: el client i la neteja poden trigar més de tres segons.
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            await probe(timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            return "available";
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Mai registrar URI, cadenes de connexió ni missatges del client amb secrets.
            logger.LogWarning("Dependency check failed for {Service} ({FailureType})", service, exception.GetType().Name);
            return "unavailable";
        }
    }
}
