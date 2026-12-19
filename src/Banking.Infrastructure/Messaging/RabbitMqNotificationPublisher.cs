using System.Text.Json;
using Banking.Application;
using Microsoft.Extensions.Logging;
using RabbitMQ.AMQP.Client;
using RabbitMQ.AMQP.Client.Impl;

namespace Banking.Infrastructure.Messaging;

/// <summary>Publica notificacions persistents esperant confirmació del broker.</summary>
public sealed class RabbitMqNotificationPublisher(RabbitMqTopology topology,
    ILogger<RabbitMqNotificationPublisher> logger) : INotificationPublisher
{
    /// <summary>Publica la notificació o informa que la publicació no és possible.</summary>
    public async Task PublishAsync(ProductInformationRequested notification, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        var publication = PublishCoreAsync(notification, timeout.Token);
        try
        {
            // El client pot continuar esperant una resposta després de cancel·lar.
            // Acotar HTTP sense reenviar el missatge ni tancar la connexió compartida.
            await publication.WaitAsync(timeout.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // No registrar URI del broker ni excepcions del client que puguin contenir credencials.
            logger.LogWarning("Notification publication not confirmed ({FailureType})", exception.GetType().Name);
            throw new DependencyUnavailableException("Publication was not confirmed; delivery may be uncertain.");
        }
        finally
        {
            // Observar també la finalització que continuï després del termini HTTP.
            if (!publication.IsCompletedSuccessfully) _ = ObserveCleanupAsync(publication);
        }
    }

    /// <summary>Reutilitza el publicador i espera el resultat Accepted del broker.</summary>
    private async Task PublishCoreAsync(ProductInformationRequested notification, CancellationToken cancellationToken)
    {
        var publisher = await topology.GetPublisherAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var message = new AmqpMessage(JsonSerializer.SerializeToUtf8Bytes(notification))
            .MessageId(notification.MessageId.ToString()).ContentType("application/json");
        var result = await publisher.PublishAsync(message, cancellationToken);
        if (result.Outcome.State != OutcomeState.Accepted)
            throw new DependencyUnavailableException("Publication was not accepted by the broker.");
        logger.LogInformation("Banking notification {MessageId} publication confirmed", notification.MessageId);
    }

    /// <summary>Observa la finalització de la tasca després de respondre un error o cancel·lació.</summary>
    private static async Task ObserveCleanupAsync(Task publication)
    {
        try { await publication; }
        catch { /* El client HTTP ja ha rebut la cancel·lació o l’error de publicació incerta. */ }
    }
}
