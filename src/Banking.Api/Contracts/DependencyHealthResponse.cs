namespace Banking.Api.Contracts;

/// <summary>Resultat sense endpoints ni credencials de les dependències.</summary>
public sealed record DependencyHealthResponse(string Status, IReadOnlyDictionary<string, string> Dependencies);
