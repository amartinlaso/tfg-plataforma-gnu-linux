using System.Text.Json.Serialization;
using Banking.Application;
using Banking.Infrastructure;

namespace Banking.Api;

/// <summary>Registra els serveis HTTP i els casos d’ús de l’API.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Compon HTTP, aplicació i infraestructura sense configurar adaptadors a la capa HTTP.</summary>
    public static IServiceCollection AddBankingServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
        // La validació nativa comprova les propietats abans d’executar el handler HTTP.
        services.AddValidation();
        services.AddOpenApi();
        services.AddProblemDetails();
        services.AddExceptionHandler<DependencyExceptionHandler>();
        services.AddScoped<ProductService>();
        services.AddScoped<ProductInformationService>();
        services.AddBankingInfrastructure(configuration);
        return services;
    }
}
