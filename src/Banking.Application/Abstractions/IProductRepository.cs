using Banking.Domain;

namespace Banking.Application;

/// <summary>Contracte de consulta i persistència dels productes.</summary>
public interface IProductRepository
{
    /// <summary>Consulta el catàleg complet ordenat per nom i identificador.</summary>
    Task<IReadOnlyList<BankingProduct>> GetAllAsync(CancellationToken cancellationToken);
    Task<BankingProduct?> FindAsync(Guid id, CancellationToken cancellationToken);
    void Add(BankingProduct product);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
