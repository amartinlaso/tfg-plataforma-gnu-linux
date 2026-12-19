using System.Text.Json;
using Banking.Application;
using Banking.Infrastructure.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Banking.Infrastructure.Caching;

/// <summary>Implementa la memòria cau Redis amb caducitat i retorn a SQL en cas de fallada.</summary>
public sealed class RedisProductCache(IConnectionMultiplexer connection, ILogger<RedisProductCache> logger,
    IOptions<BankingSettings> settings) : IProductCache
{
    private const string ListKey = "banking:v1:products:all";

    /// <summary>Llegeix la llista completa, inclosa una llista buida desada.</summary>
    public async Task<IReadOnlyList<ProductDetails>?> GetAllAsync(CancellationToken cancellationToken)
    {
        try
        {
            var value = await connection.GetDatabase().StringGetAsync(ListKey).WaitAsync(cancellationToken);
            return value.IsNullOrEmpty ? null : JsonSerializer.Deserialize<ProductDetails[]>(value.ToString());
        }
        catch (Exception exception) when (exception is RedisException or JsonException)
        {
            logger.LogWarning("Banking list cache read failed ({FailureType}); reading SQL", exception.GetType().Name);
            return null;
        }
    }

    /// <summary>Desa la llista amb el TTL configurat, independentment de les claus individuals.</summary>
    public async Task SetAllAsync(IReadOnlyList<ProductDetails> products, CancellationToken cancellationToken)
    {
        try
        {
            await connection.GetDatabase().StringSetAsync(ListKey, JsonSerializer.Serialize(products),
                TimeSpan.FromSeconds(settings.Value.Redis.CacheTtlSeconds)).WaitAsync(cancellationToken);
        }
        catch (RedisException exception)
        {
            logger.LogWarning("Banking list cache write failed ({FailureType})", exception.GetType().Name);
        }
    }

    /// <summary>Elimina la llista perquè la pròxima lectura recarregui SQL.</summary>
    public Task RemoveAllAsync(CancellationToken cancellationToken) => RemoveKeyAsync(ListKey, cancellationToken);

    /// <summary>Construeix la clau Redis compartida entre els colors de l’API.</summary>
    private static string Key(Guid id) => $"banking:v1:product:{id}";

    /// <summary>Consulta el producte per identificador.</summary>
    public async Task<ProductDetails?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var value = await connection.GetDatabase().StringGetAsync(Key(id)).WaitAsync(cancellationToken);
            return value.IsNullOrEmpty ? null : JsonSerializer.Deserialize<ProductDetails>(value.ToString());
        }
        catch (Exception exception) when (exception is RedisException or JsonException)
        {
            logger.LogWarning("Banking cache read failed ({FailureType}); reading SQL", exception.GetType().Name);
            return null;
        }
    }

    /// <summary>Desa el producte amb el TTL configurat a Redis:CacheTtlSeconds.</summary>
    public async Task SetAsync(ProductDetails product, CancellationToken cancellationToken)
    {
        try
        {
            await connection.GetDatabase().StringSetAsync(Key(product.Id), JsonSerializer.Serialize(product),
                TimeSpan.FromSeconds(settings.Value.Redis.CacheTtlSeconds)).WaitAsync(cancellationToken);
        }
        catch (RedisException exception)
        {
            logger.LogWarning("Banking cache write failed ({FailureType})", exception.GetType().Name);
        }
    }

    /// <summary>Invalida la còpia del producte a la memòria cau.</summary>
    public Task RemoveAsync(Guid id, CancellationToken cancellationToken) => RemoveKeyAsync(Key(id), cancellationToken);

    private async Task RemoveKeyAsync(string key, CancellationToken cancellationToken)
    {
        try { await connection.GetDatabase().KeyDeleteAsync(key).WaitAsync(cancellationToken); }
        catch (RedisException exception)
        {
            logger.LogWarning("Banking cache invalidation failed for {EntryType} ({FailureType}); SQL write remains committed",
                key == ListKey ? "list" : "product", exception.GetType().Name);
        }
    }
}
