namespace Banking.Application;

/// <summary>Contracte de lectura, escriptura i invalidació de la memòria cau.</summary>
public interface IProductCache
{
    /// <summary>Llegeix la llista; null indica absència de cau i una llista buida és un hit.</summary>
    Task<IReadOnlyList<ProductDetails>?> GetAllAsync(CancellationToken cancellationToken);
    /// <summary>Desa la llista completa amb caducitat.</summary>
    Task SetAllAsync(IReadOnlyList<ProductDetails> products, CancellationToken cancellationToken);
    /// <summary>Invalida la llista després d’una escriptura SQL confirmada.</summary>
    Task RemoveAllAsync(CancellationToken cancellationToken);
    Task<ProductDetails?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task SetAsync(ProductDetails product, CancellationToken cancellationToken);
    Task RemoveAsync(Guid id, CancellationToken cancellationToken);
}
