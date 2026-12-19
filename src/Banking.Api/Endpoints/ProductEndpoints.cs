using Banking.Api.Contracts;
using Banking.Application;
using Microsoft.AspNetCore.Http.HttpResults;
using Scalar.AspNetCore;

namespace Banking.Api.Endpoints;

/// <summary>Defineix les rutes HTTP de consulta, alta i modificació de productes.</summary>
public static class ProductEndpoints
{
    /// <summary>Registra GET, POST i PUT amb els seus contractes HTTP.</summary>
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var products = endpoints.MapGroup("/api/products").WithTags("Productes")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        products.MapGet("", GetAllAsync).WithName("GetProducts")
            .WithSummary("Llistar productes")
            .WithDescription("Consulta tots els productes del catàleg. Retorna una llista buida si no hi ha productes. La lectura pot omplir la memòria cau i conserva les dades de SQL.");
        products.MapGet("/{id:guid}", GetAsync).WithName("GetProduct")
            .WithSummary("Consultar un producte per ID")
            .WithDescription("Consulta les dades del producte indicat per id. Retorna 404 si no existeix. La lectura pot omplir la memòria cau i conserva les dades de SQL.");
        products.MapPost("", CreateAsync).WithName("CreateProduct").ProducesValidationProblem()
            .WithSummary("Crear un producte nou")
            .WithDescription("Afegeix un producte al catàleg amb les dades del cos JSON i genera un ID nou. Retorna 201 i la ubicació del producte creat. Per modificar un producte existent, utilitza PUT /api/products/{id}.");
        products.MapPut("/{id:guid}", UpdateAsync).WithName("UpdateProduct").ProducesValidationProblem()
            .WithSummary("Modificar un producte existent")
            .WithDescription("Actualitza el nom, el tipus, la comissió mensual i l’interès anual del producte indicat per id. Cal enviar tots aquests camps al cos JSON. Retorna 200 amb les dades actualitzades o 404 si no existeix; no crea productes nous.");
        return endpoints;
    }

    /// <summary>Retorna el catàleg complet o una llista buida amb HTTP 200.</summary>
    private static async Task<Ok<IReadOnlyList<ProductDetails>>> GetAllAsync(
        ProductService products, CancellationToken cancellationToken) =>
        TypedResults.Ok(await products.GetAllAsync(cancellationToken));

    // Els resultats tipats descriuen les alternatives HTTP també a OpenAPI.
    /// <summary>Consulta el producte per identificador.</summary>
    private static async Task<Results<Ok<ProductDetails>, NotFound>> GetAsync(
        Guid id, ProductService products, CancellationToken cancellationToken)
    {
        var product = await products.GetAsync(id, cancellationToken);
        return product is null ? TypedResults.NotFound() : TypedResults.Ok(product);
    }

    /// <summary>Crea un producte i en retorna les dades.</summary>
    private static async Task<Created<ProductDetails>> CreateAsync(
        ProductRequest request, ProductService products, CancellationToken cancellationToken)
    {
        var product = await products.CreateAsync(request.Name, request.Type, request.MonthlyFee,
            request.AnnualInterestRate, cancellationToken);
        // Location relativa perquè el client pugui seguir-la a través de KrakenD.
        return TypedResults.Created($"/api/products/{product.Id}", product);
    }

    /// <summary>Delega la modificació al servei de productes i retorna 200 o 404.</summary>
    private static async Task<Results<Ok<ProductDetails>, NotFound>> UpdateAsync(
        Guid id, ProductRequest request, ProductService products, CancellationToken cancellationToken)
    {
        var product = await products.UpdateAsync(id, request.Name, request.Type, request.MonthlyFee,
            request.AnnualInterestRate, cancellationToken);
        return product is null ? TypedResults.NotFound() : TypedResults.Ok(product);
    }
}
