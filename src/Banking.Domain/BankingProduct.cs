namespace Banking.Domain;

/// <summary>Tipus de producte bancari disponibles al catàleg fictici.</summary>
public enum BankingProductType { Account = 1, Card = 2, Deposit = 3 }

/// <summary>Producte bancari fictici que protegeix les invariants del domini.</summary>
public sealed class BankingProduct
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public BankingProductType Type { get; private set; }
    public decimal MonthlyFee { get; private set; }
    public decimal AnnualInterestRate { get; private set; }

    /// <summary>Constructor reservat a la materialització d’EF Core.</summary>
    private BankingProduct() { }

    /// <summary>Construeix un producte vàlid amb identificador i condicions inicials.</summary>
    public BankingProduct(Guid id, string name, BankingProductType type,
        decimal monthlyFee, decimal annualInterestRate)
    {
        if (id == Guid.Empty) throw new ArgumentException("Product ID is required.", nameof(id));
        Id = id;
        Update(name, type, monthlyFee, annualInterestRate);
    }

    // Les invariants també es validen al domini per als consumidors que no passen per HTTP.
    /// <summary>Valida i aplica les noves condicions del producte.</summary>
    public void Update(string name, BankingProductType type, decimal monthlyFee, decimal annualInterestRate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Trim().Length > 120) throw new ArgumentException("Name exceeds 120 characters.", nameof(name));
        if (!Enum.IsDefined(type)) throw new ArgumentOutOfRangeException(nameof(type));
        if (monthlyFee < 0 || monthlyFee > 999999.99m || decimal.Round(monthlyFee, 2) != monthlyFee)
            throw new ArgumentOutOfRangeException(nameof(monthlyFee));
        if (annualInterestRate < 0 || annualInterestRate > 100 || decimal.Round(annualInterestRate, 4) != annualInterestRate)
            throw new ArgumentOutOfRangeException(nameof(annualInterestRate));
        Name = name.Trim();
        Type = type;
        MonthlyFee = monthlyFee;
        AnnualInterestRate = annualInterestRate;
    }
}
