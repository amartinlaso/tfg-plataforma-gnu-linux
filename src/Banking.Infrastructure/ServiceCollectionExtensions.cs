using Banking.Application;
using Banking.Infrastructure.Caching;
using Banking.Infrastructure.Configuration;
using Banking.Infrastructure.Diagnostics;
using Banking.Infrastructure.Messaging;
using Banking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Banking.Infrastructure;

/// <summary>Compon els adaptadors tècnics i la configuració tipada del prototip.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Selecciona SQL, Redis i RabbitMQ segons la configuració de l’arrencada.</summary>
    public static IServiceCollection AddBankingInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // La configuració selecciona els adaptadors; DI proporciona els valors tipats amb IOptions.
        services.AddSingleton<DependencyHealthService>();
        var settings = configuration.Get<BankingSettings>() ?? new BankingSettings();
        services.AddOptions<BankingSettings>().Bind(configuration)
            .Validate(settings => !settings.Redis.Enabled || settings.Redis.CacheTtlSeconds > 0,
                "Redis:CacheTtlSeconds must be greater than zero.")
            .Validate(settings => !settings.Redis.Enabled || !string.IsNullOrWhiteSpace(settings.Redis.ConnectionString),
                "Redis connection configuration is required.")
            .Validate(settings => !settings.RabbitMq.Enabled ||
                (Uri.TryCreate(settings.RabbitMq.Uri, UriKind.Absolute, out var uri) &&
                 (uri.Scheme == "amqp" || uri.Scheme == "amqps") && !string.IsNullOrWhiteSpace(settings.RabbitMq.Queue)),
                "RabbitMQ URI and queue are required.")
            .Validate(settings => !settings.RabbitMq.Enabled || settings.RabbitMq.ProcessingDelaySeconds is >= 0 and <= 60,
                "RabbitMQ processing delay must be between 0 and 60 seconds.").ValidateOnStart();
        // El consumidor i la topologia només reben la secció que necessiten, sense copiar valors.
        services.AddSingleton<IOptions<RabbitMqOptions>>(provider =>
            Options.Create(provider.GetRequiredService<IOptions<BankingSettings>>().Value.RabbitMq));

        if (settings.Database.Enabled)
            services.AddScoped<IProductRepository, SqlProductRepository>();
        else
            services.AddScoped<IProductRepository>(_ =>
                throw new DependencyUnavailableException("SQL Server is disabled."));
        services.AddDbContext<BankingDbContext>((provider, options) =>
        {
            var connection = provider.GetRequiredService<IOptions<BankingSettings>>().Value.ConnectionStrings.Banking;
            if (string.IsNullOrWhiteSpace(connection))
                throw new InvalidOperationException("ConnectionStrings:Banking is required.");
            options.UseSqlServer(connection, sql => sql.CommandTimeout(2)).EnableSensitiveDataLogging(false);
        });

        if (settings.Redis.Enabled)
        {
            services.AddSingleton<IConnectionMultiplexer>(provider =>
            {
                var connection = provider.GetRequiredService<IOptions<BankingSettings>>().Value.Redis.ConnectionString;
                return ConnectionMultiplexer.Connect(RedisConnection.Configure(connection));
            });
            services.AddSingleton<IProductCache, RedisProductCache>();
        }
        else services.AddSingleton<IProductCache, DisabledProductCache>();

        if (settings.RabbitMq.Enabled)
        {
            services.AddSingleton<RabbitMqTopology>();
            services.AddSingleton<INotificationPublisher, RabbitMqNotificationPublisher>();
            if (settings.RabbitMq.ConsumerEnabled)
                services.AddHostedService<BankingNotificationConsumer>();
        }
        else services.AddScoped<INotificationPublisher, DisabledNotificationPublisher>();
        return services;
    }
}
