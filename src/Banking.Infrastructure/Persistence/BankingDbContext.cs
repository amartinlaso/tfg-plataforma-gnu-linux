using Banking.Domain;
using Microsoft.EntityFrameworkCore;

namespace Banking.Infrastructure.Persistence;

/// <summary>Defineix el model relacional i les restriccions del catàleg bancari.</summary>
public sealed class BankingDbContext(DbContextOptions<BankingDbContext> options) : DbContext(options)
{
    public DbSet<BankingProduct> Products => Set<BankingProduct>();

    /// <summary>Comprova que el catàleg és accessible encara que la taula sigui buida.</summary>
    public Task CheckCatalogAsync(CancellationToken cancellationToken) =>
        Products.AsNoTracking().Select(product => product.Id).Take(1).ToListAsync(cancellationToken);

    /// <summary>Configura taula, tipus, precisions i restriccions SQL dels productes.</summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<BankingProduct>();
        product.ToTable("BankingProducts", "banking", table =>
        {
            table.HasCheckConstraint("CK_BankingProducts_Name", "LEN(LTRIM(RTRIM([Name]))) > 0");
            table.HasCheckConstraint("CK_BankingProducts_Type", "[Type] IN (1, 2, 3)");
            table.HasCheckConstraint("CK_BankingProducts_MonthlyFee", "[MonthlyFee] >= 0");
            table.HasCheckConstraint("CK_BankingProducts_AnnualInterestRate", "[AnnualInterestRate] BETWEEN 0 AND 100");
        });
        product.HasKey(p => p.Id);
        product.Property(p => p.Id).ValueGeneratedNever();
        product.Property(p => p.Name).HasMaxLength(120).IsRequired();
        product.Property(p => p.MonthlyFee).HasPrecision(8, 2);
        product.Property(p => p.AnnualInterestRate).HasPrecision(7, 4);
    }
}
