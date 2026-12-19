using Banking.Api.Contracts;
using Banking.Application;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Banking.Api.Endpoints;

/// <summary>Defineix la sol·licitud d’informació d’un producte existent.</summary>
public static class NotificationEndpoints
{
    /// <summary>Registra la sol·licitud i els seus possibles errors.</summary>
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/products/{id}/information-requests", PublishAsync)
            .WithTags("Informació de productes")
            .WithName("RequestProductInformation")
            .WithSummary("Sol·licitar informació d’un producte")
            .WithDescription("Sol·licita l’enviament simulat d’informació del producte indicat per id, sense cos JSON. Consulta les condicions actuals a SQL, sense cau. Retorna 202 quan RabbitMQ confirma la publicació; no confirma el processament ni envia cap correu real. Retorna 404 si el producte no existeix o 503 si falla una dependència necessària.")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }

    /// <summary>Tradueix el resultat del cas d’ús a la resposta HTTP.</summary>
    private static async Task<Results<Accepted<NotificationAccepted>, NotFound>> PublishAsync(
        Guid id, ProductInformationService service, CancellationToken cancellationToken)
    {
        var messageId = await service.RequestAsync(id, cancellationToken);
        if (messageId is null) return TypedResults.NotFound();
        return TypedResults.Accepted((string?)null, new NotificationAccepted(messageId.Value));
    }
}
