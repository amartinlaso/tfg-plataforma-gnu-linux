using Banking.Infrastructure.Configuration;
using System.Text.Json;
using Banking.Application;
using Banking.Domain;
using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.AMQP.Client;

namespace Banking.Infrastructure.Messaging;

/// <summary>Consumeix notificacions dins de l’API i simula el processament amb ACK manual.</summary>
public sealed class BankingNotificationConsumer(RabbitMqTopology topology,
    IOptions<RabbitMqOptions> options,
    ILogger<BankingNotificationConsumer> logger) : BackgroundService
{
    /// <summary>Recrea la connexió i la subscripció quan es tanca alguna de les dues.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                logger.LogWarning("Banking consumer subscription failed ({FailureType}); retrying in five seconds", exception.GetType().Name);
            }
            try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        using var connection = await topology.ConnectConsumerAsync(stoppingToken);
        try
        {
            await topology.DeclareAsync(connection);
            using var subscription = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            var deliveryToken = subscription.Token;
            using var consumer = await connection.ConsumerBuilder().Queue(topology.Queue).InitialCredits(1)
                .MessageHandler((context, message) => ProcessDeliveryAsync(context, message, deliveryToken))
                .BuildAndStartAsync(stoppingToken);
            try
            {
                while (connection.State == State.Open && consumer.State == State.Open)
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
            finally
            {
                // Una subscripció perduda ha de cancel·lar els lliuraments pendents encara que l’API continuï activa.
                await subscription.CancelAsync();
                await consumer.CloseAsync();
            }
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    /// <summary>Valida la notificació, simula el treball i confirma només quan acaba.</summary>
    private async Task ProcessDeliveryAsync(IContext context, IMessage delivery,
        CancellationToken stoppingToken)
    {
        try { await ProcessMessageAsync(context, delivery, stoppingToken); }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        catch (Exception exception)
        {
            logger.LogWarning("Banking notification processing failed ({FailureType}); requeueing", exception.GetType().Name);
            // Evitar un bucle immediat quan falla el processament simulat.
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                context.Requeue();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        }
    }

    private async Task ProcessMessageAsync(IContext context, IMessage delivery, CancellationToken stoppingToken)
    {
        ProductInformationRequested message;
        try
        {
            message = JsonSerializer.Deserialize<ProductInformationRequested>(delivery.Body())
                ?? throw new JsonException("Invalid notification.");
            if (message.MessageId == Guid.Empty || message.Product is null)
                throw new JsonException("Invalid product information request.");
            // Aplicar també les invariants als missatges que no provenen de l’API.
            _ = new BankingProduct(message.Product.Id, message.Product.Name, message.Product.Type,
                message.Product.MonthlyFee, message.Product.AnnualInterestRate);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            context.Discard();
            logger.LogWarning("Invalid banking notification {MessageId} rejected to error queue",
                delivery.MessageId());
            return;
        }

        logger.LogInformation("Received banking notification {MessageId} instance {Instance} redelivered {Redelivered}",
            message.MessageId, Environment.MachineName, delivery.DeliveryCount() > 0);
        await Task.Delay(TimeSpan.FromSeconds(options.Value.ProcessingDelaySeconds), stoppingToken);
        var subject = $"Informació del producte {message.Product.Name}";
        var body = string.Create(CultureInfo.InvariantCulture,
            $"Producte: {message.Product.Name}. Tipus: {message.Product.Type}. Quota mensual: {message.Product.MonthlyFee:0.00}. Interès anual: {message.Product.AnnualInterestRate:0.####}%.");
        // Punt equivalent al servei de correu real: només registrar, sense enviar ni desar dades personals.
        logger.LogInformation("Simulated product information email {MessageId} recipient {Recipient} subject {Subject} body {Body}",
            message.MessageId, "demo@example.invalid", subject, body);
        logger.LogInformation("Processed banking notification {MessageId} product {ProductId} release {Release} instance {Instance} redelivered {Redelivered}",
            message.MessageId, message.Product.Id,
            typeof(BankingNotificationConsumer).Assembly.GetName().Version,
            Environment.MachineName, delivery.DeliveryCount() > 0);
        context.Accept();
        logger.LogInformation("Banking notification {MessageId} ACK sent", message.MessageId);
    }
}
