using Banking.Application;

namespace Banking.Infrastructure.Caching;

/// <summary>Amb la cau desactivada, les lectures retornen null i les escriptures i invalidacions s’ignoren.</summary>
public sealed class DisabledProductCache : IProductCache
{
    public Task<IReadOnlyList<ProductDetails>?> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProductDetails>?>(null);
    public Task SetAllAsync(IReadOnlyList<ProductDetails> products, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task RemoveAllAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<ProductDetails?> GetAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<ProductDetails?>(null);
    public Task SetAsync(ProductDetails product, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task RemoveAsync(Guid id, CancellationToken cancellationToken) => Task.CompletedTask;
}
