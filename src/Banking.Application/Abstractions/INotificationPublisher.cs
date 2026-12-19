namespace Banking.Application;

/// <summary>Contracte de publicació de notificacions simulades.</summary>
public interface INotificationPublisher
{
    Task PublishAsync(ProductInformationRequested notification, CancellationToken cancellationToken);
}
