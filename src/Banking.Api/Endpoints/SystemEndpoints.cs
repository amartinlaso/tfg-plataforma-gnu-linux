using Banking.Infrastructure.Configuration;
using Microsoft.Extensions.Options;
using Banking.Infrastructure.Persistence;

namespace Banking.Api.Endpoints;

/// <summary>Agrupa les rutes de versió i salut de l’API.</summary>
public static class SystemEndpoints
{
    /// <summary>Publica la versió compilada, liveness i readiness SQL.</summary>
    public static void MapSystemEndpoints(this WebApplication app, string version)
    {
        app.MapGet("/version", () => Results.Ok(new { version }))
            .WithTags("Estat de l’API")
            .WithSummary("Consultar la versió de l’API")
            .WithDescription("Retorna la versió al binari. No consulta SQL, Redis ni RabbitMQ.");
        app.MapGet("/health/live", () => Results.Ok(new { status = "alive" }))
            .WithTags("Estat de l’API")
            .WithSummary("Comprovar si l’API està en execució")
            .WithDescription("Retorna 200 si HTTP respon. No comprova la disponibilitat de les dependències.");
        app.MapGet("/health/ready", async (IOptions<BankingSettings> options, IServiceProvider services, CancellationToken cancellationToken) =>
        {
            if (!options.Value.Database.Enabled)
                return Results.Problem(statusCode: 503, title: "Banking database is disabled");
            try
            {
                var database = services.GetRequiredService<BankingDbContext>();
                await database.CheckCatalogAsync(cancellationToken);
                return Results.Ok(new { status = "ready" });
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                return Results.Problem(statusCode: 503, title: "Banking database is not ready");
            }
        }).WithTags("Estat de l’API")
            .WithSummary("Comprovar si SQL està preparat")
            .WithDescription("Comprova la connexió SQL i la consulta del catàleg, sense crear dades. Retorna 200 si funciona o 503 si falla o Database:Enabled és false. No comprova Redis ni RabbitMQ.")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }
}
