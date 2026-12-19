using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Banking.Domain;

namespace Banking.Api.Contracts;

// La validació nativa llegeix atributs de propietat, no de paràmetre del constructor.
/// <summary>Contracte d’entrada HTTP amb validació dels camps del producte.</summary>
public sealed record ProductRequest(
    [property: Required, StringLength(120)] string Name,
    [property: EnumDataType(typeof(BankingProductType))] BankingProductType Type,
    [property: JsonRequired, Range(typeof(decimal), "0", "999999.99", ParseLimitsInInvariantCulture = true)] decimal MonthlyFee,
    [property: JsonRequired, Range(typeof(decimal), "0", "100")] decimal AnnualInterestRate) : IValidatableObject
{
    /// <summary>Comprova les restriccions addicionals del contracte d’entrada.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Name))
            yield return new ValidationResult("Name is required.", [nameof(Name)]);
        if (decimal.Round(MonthlyFee, 2) != MonthlyFee)
            yield return new ValidationResult("Use at most two decimal places.", [nameof(MonthlyFee)]);
        if (decimal.Round(AnnualInterestRate, 4) != AnnualInterestRate)
            yield return new ValidationResult("Use at most four decimal places.", [nameof(AnnualInterestRate)]);
    }
}
