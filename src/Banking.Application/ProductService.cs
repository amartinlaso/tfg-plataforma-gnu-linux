using Banking.Domain;

namespace Banking.Application;

/// <summary>Coordina el catàleg SQL i la memòria cau dels productes.</summary>
public sealed class ProductService(IProductRepository repository, IProductCache cache)
{
    /// <summary>Consulta la llista en cau o carrega SQL i en desa una còpia.</summary>
    public async Task<IReadOnlyList<ProductDetails>> GetAllAsync(CancellationToken cancellationToken)
    {
        var cached = await cache.GetAllAsync(cancellationToken);
        if (cached is not null) return cached;
        var products = await repository.GetAllAsync(cancellationToken);
        var details = products.Select(ProductDetails.From).ToArray();
        await cache.SetAllAsync(details, cancellationToken);
        return details;
    }

    /// <summary>Consulta el producte per identificador.</summary>
    public async Task<ProductDetails?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var cached = await cache.GetAsync(id, cancellationToken);
        if (cached is not null) return cached;
        var product = await repository.FindAsync(id, cancellationToken);
        if (product is null) return null;
        var details = ProductDetails.From(product);
        await cache.SetAsync(details, cancellationToken);
        return details;
    }

    /// <summary>Crea un producte i en retorna les dades.</summary>
    public async Task<ProductDetails> CreateAsync(string name, BankingProductType type,
        decimal monthlyFee, decimal annualInterestRate, CancellationToken cancellationToken)
    {
        var product = new BankingProduct(Guid.NewGuid(), name, type, monthlyFee, annualInterestRate);
        repository.Add(product);
        await repository.SaveChangesAsync(cancellationToken);
        await cache.RemoveAllAsync(cancellationToken);
        return ProductDetails.From(product);
    }

    /// <summary>Modifica el producte i invalida la memòria cau després de desar-lo.</summary>
    public async Task<ProductDetails?> UpdateAsync(Guid id, string name, BankingProductType type,
        decimal monthlyFee, decimal annualInterestRate, CancellationToken cancellationToken)
    {
        var product = await repository.FindAsync(id, cancellationToken);
        if (product is null) return null;
        product.Update(name, type, monthlyFee, annualInterestRate);
        // SQL és la font de dades: invalidar la memòria cau només després de confirmar el desament.
        // Una lectura concurrent pot tornar a desar un valor antic; la consistència és eventual.
        await repository.SaveChangesAsync(cancellationToken);
        await cache.RemoveAsync(id, cancellationToken);
        await cache.RemoveAllAsync(cancellationToken);
        return ProductDetails.From(product);
    }
}
