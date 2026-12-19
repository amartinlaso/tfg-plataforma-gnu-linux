using Banking.Application;
using Banking.Domain;
using Microsoft.EntityFrameworkCore;

namespace Banking.Infrastructure.Persistence;

/// <summary>Persisteix els productes amb el context EF de la petició.</summary>
public sealed class SqlProductRepository(BankingDbContext context) : IProductRepository
{
    /// <summary>Llegeix tots els productes sense seguiment i amb ordre estable.</summary>
    public async Task<IReadOnlyList<BankingProduct>> GetAllAsync(CancellationToken cancellationToken) =>
        await context.Products.AsNoTracking().OrderBy(product => product.Name).ThenBy(product => product.Id)
            .ToListAsync(cancellationToken);

    /// <summary>Consulta un producte pel seu identificador.</summary>
    public Task<BankingProduct?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.Products.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    /// <summary>Registra el producte al context; el desament es fa per separat.</summary>
    public void Add(BankingProduct product) => context.Products.Add(product);

    /// <summary>Desa els canvis pendents respectant la cancel·lació.</summary>
    public async Task SaveChangesAsync(CancellationToken cancellationToken) =>
        await context.SaveChangesAsync(cancellationToken);
}
