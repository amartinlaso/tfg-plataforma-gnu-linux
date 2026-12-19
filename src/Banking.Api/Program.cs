using System.Reflection;
using Banking.Api;
using Microsoft.AspNetCore.Http.Features;
using Banking.Api.Endpoints;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
// El JSON privat és opcional, comparteix les claus d’appsettings i queda fora de Git.
// Conservar la precedència de variables d’entorn i arguments en contenidors.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables().AddCommandLine(args);
builder.Services.AddBankingServices(builder.Configuration);
var version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
    .InformationalVersion.Split('+', 2)[0];
builder.AddBankingTelemetry(version);

var app = builder.Build();
await app.InitializeBankingDatabaseAsync();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException requestError
        ? requestError.StatusCode : StatusCodes.Status500InternalServerError,
    SuppressDiagnosticsCallback = context => DependencyExceptionHandler.IsDependencyFailure(context.Exception)
});
// Les mètriques HTTP descriuen les rutes de negoci, sense probes ni documentació.
app.Use(async (context, next) =>
{
    if (!context.Request.Path.StartsWithSegments("/api") &&
        context.Features.Get<IHttpMetricsTagsFeature>() is { } metrics)
        metrics.MetricsDisabled = true;
    await next(context);
});
app.MapProductEndpoints();
app.MapNotificationEndpoints();
app.MapSystemEndpoints(version);
app.MapDependencyEndpoints();

// Documentació disponible en tots els entorns del laboratori.
app.MapOpenApi();
app.MapScalarApiReference();

app.Run();

/// <summary>Punt d’entrada de l’API, accessible també des de les proves HTTP.</summary>
public partial class Program;
