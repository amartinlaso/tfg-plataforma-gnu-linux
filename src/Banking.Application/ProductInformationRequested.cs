namespace Banking.Application;

/// <summary>Sol·licitud amb una còpia de les condicions del producte, sense dades de clients.</summary>
public sealed record ProductInformationRequested(Guid MessageId, ProductDetails Product);
