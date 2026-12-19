using Banking.Application;

namespace Banking.Infrastructure.Messaging;

/// <summary>Retorna un error explícit quan RabbitMQ està desactivat.</summary>
public sealed class DisabledNotificationPublisher : INotificationPublisher
{
    /// <summary>Rebutja la publicació perquè RabbitMQ està desactivat.</summary>
    public Task PublishAsync(ProductInformationRequested notification, CancellationToken cancellationToken) =>
        throw new DependencyUnavailableException("RabbitMQ integration is disabled.");
}
