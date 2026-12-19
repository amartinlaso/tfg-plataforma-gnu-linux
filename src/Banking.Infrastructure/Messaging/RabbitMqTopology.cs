using Banking.Infrastructure.Configuration;
using Microsoft.Extensions.Options;
using RabbitMQ.AMQP.Client;
using RabbitMQ.AMQP.Client.Impl;

namespace Banking.Infrastructure.Messaging;

/// <summary>Comparteix la connexió i el publicador AMQP 1.0 durant la vida de l’API.</summary>
public sealed class RabbitMqTopology(IOptions<RabbitMqOptions> options) : IAsyncDisposable
{
    private readonly object gate = new();
    private readonly IEnvironment environment = AmqpEnvironment.Create(CreateSettings(options.Value));
    private Task<(IConnection Connection, IPublisher Publisher)>? session;
    private bool disposed;

    public string Queue => options.Value.Queue;

    /// <summary>Conserva el vhost i les credencials existents, amb autenticació SASL PLAIN.</summary>
    private static ConnectionSettings CreateSettings(RabbitMqOptions options) =>
        new(new Uri(options.Uri), saslMechanism: SaslMechanism.Plain);

    /// <summary>Obre una connexió independent per al diagnòstic, sense declarar cues.</summary>
    public Task<IConnection> ConnectAsync(CancellationToken cancellationToken) =>
        environment.CreateConnectionAsync(CreateSettings(options.Value), cancellationToken);

    /// <summary>Obre una connexió de consum que el servei recrea si es perd la subscripció.</summary>
    internal Task<IConnection> ConnectConsumerAsync(CancellationToken cancellationToken)
    {
        var settings = CreateSettings(options.Value);
        settings.Recovery.Activated(false);
        return environment.CreateConnectionAsync(settings, cancellationToken);
    }

    /// <summary>Retorna la connexió compartida; el client recupera les desconnexions.</summary>
    public async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken) =>
        (await GetSessionAsync(cancellationToken)).Connection;

    /// <summary>Retorna el publicador compartit, segur per a peticions concurrents.</summary>
    public async Task<IPublisher> GetPublisherAsync(CancellationToken cancellationToken) =>
        (await GetSessionAsync(cancellationToken)).Publisher;

    private Task<(IConnection Connection, IPublisher Publisher)> GetSessionAsync(CancellationToken cancellationToken)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            // Un primer intent fallit es pot repetir; una sessió en recuperació queda a càrrec del client.
            if (session is null || session.IsFaulted || session.IsCanceled ||
                (session.IsCompletedSuccessfully && session.Result.Connection.State == State.Closed))
                session = OpenSessionAsync();
            return session.WaitAsync(cancellationToken);
        }
    }

    private async Task<(IConnection, IPublisher)> OpenSessionAsync()
    {
        var connection = await environment.CreateConnectionAsync();
        try
        {
            await DeclareAsync(connection);
            var publisher = await connection.PublisherBuilder().Queue(Queue).BuildAsync();
            lock (gate)
            {
                // Si l’API s’ha aturat durant l’obertura, no conservar recursos arribats tard.
                ObjectDisposedException.ThrowIf(disposed, this);
            }
            return (connection, publisher);
        }
        catch
        {
            await connection.CloseAsync();
            throw;
        }
    }

    /// <summary>Declara les mateixes cues duradores i el mateix destí d’errors.</summary>
    public async Task DeclareAsync(IConnection connection)
    {
        var management = connection.Management();
        await management.Queue(Queue + ".errors").Type(QueueType.CLASSIC)
            .Exclusive(false).AutoDelete(false).DeclareAsync();
        await management.Queue(Queue).Type(QueueType.CLASSIC).Exclusive(false).AutoDelete(false)
            .DeadLetterExchange("").DeadLetterRoutingKey(Queue + ".errors").DeclareAsync();
    }

    /// <summary>Tanca els recursos AMQP en aturar l’API.</summary>
    public async ValueTask DisposeAsync()
    {
        lock (gate) disposed = true;
        await environment.CloseAsync();
    }
}
