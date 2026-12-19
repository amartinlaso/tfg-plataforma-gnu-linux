using Banking.Domain;
using Microsoft.EntityFrameworkCore;

namespace Banking.Infrastructure.Persistence;

/// <summary>Genera productes ficticis aleatoris només quan el catàleg és buit.</summary>
public static class SeedData
{
    /// <summary>Genera la quantitat indicada de productes si no hi ha dades.</summary>
    public static async Task InitializeAsync(BankingDbContext database, int productCount = 20,
        CancellationToken cancellationToken = default)
    {
        if (productCount < 0) throw new ArgumentOutOfRangeException(nameof(productCount));

        if (await database.Products.AnyAsync(cancellationToken)) return;

        var types = Enum.GetValues<BankingProductType>();

        for (var index = 0; index < productCount; index++)
        {
            var productType = types[Random.Shared.Next(types.Length)];

            database.Products.Add(
                new BankingProduct(
                    Guid.NewGuid(),
                    $"{productType} {Random.Shared.Next(100000, 1000000)}",
                    productType,
                    Random.Shared.Next(0, 5001) / 100m,
                    Random.Shared.Next(0, 100001) / 10000m));
        }

        await database.SaveChangesAsync(cancellationToken);
    }
}
