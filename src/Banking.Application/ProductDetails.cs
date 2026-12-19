using Banking.Domain;

namespace Banking.Application;

/// <summary>Dades del producte retornades pels casos d’ús i desades a la memòria cau.</summary>
public sealed record ProductDetails(Guid Id, string Name, BankingProductType Type,
    decimal MonthlyFee, decimal AnnualInterestRate)
{
    /// <summary>Converteix el producte de domini al contracte de sortida.</summary>
    public static ProductDetails From(BankingProduct product) => new(product.Id, product.Name,
        product.Type, product.MonthlyFee, product.AnnualInterestRate);
}
