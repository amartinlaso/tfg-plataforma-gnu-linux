namespace Banking.Application;

/// <summary>Sol·licita informació d’un producte existent amb les condicions actuals de SQL.</summary>
public sealed class ProductInformationService(
    IProductRepository repository, INotificationPublisher publisher)
{
    /// <summary>Publica la sol·licitud; null indica que el producte no existeix.</summary>
    public async Task<Guid?> RequestAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await repository.FindAsync(productId, cancellationToken);
        if (product is null) return null;

        var request = new ProductInformationRequested(Guid.NewGuid(), ProductDetails.From(product));
        // Esperar la confirmació del broker abans de retornar l’identificador.
        await publisher.PublishAsync(request, cancellationToken);
        return request.MessageId;
    }
}
