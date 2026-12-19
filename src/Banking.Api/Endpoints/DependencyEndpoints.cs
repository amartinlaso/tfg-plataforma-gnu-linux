using Banking.Api.Contracts;
using Banking.Infrastructure.Diagnostics;

namespace Banking.Api.Endpoints;

/// <summary>Diagnòstic manual de les dependències directes, sense modificar dades.</summary>
public static class DependencyEndpoints
{
    /// <summary>Publica l’estat individual de SQL, Redis i RabbitMQ.</summary>
    public static void MapDependencyEndpoints(this WebApplication app)
    {
        app.MapGet("/health/dependencies", async (DependencyHealthService service, CancellationToken cancellationToken) =>
        {
            var dependencies = await service.CheckAsync(cancellationToken);
            var available = !dependencies.Values.Contains("unavailable");
            return Results.Json(new DependencyHealthResponse(available ? "available" : "unavailable", dependencies),
                statusCode: available ? 200 : 503);
        }).WithTags("Estat de l’API")
            .WithSummary("Consultar l’estat de SQL, Redis i RabbitMQ")
            .WithDescription("Diagnòstic manual en paral·lel: sol·licita cancel·lació als 3 segons per servei; la resposta pot trigar més segons els terminis del client i el tancament de connexions. Consulta SQL, executa PING a Redis i obre una connexió autenticada a RabbitMQ, sense modificar dades ni publicar missatges. Indica available, unavailable o disabled. Retorna 503 si falla alguna dependència habilitada; no substitueix readiness ni verifica la publicació o el consum.")
            .Produces<DependencyHealthResponse>(200)
            .Produces<DependencyHealthResponse>(503);
    }
}
