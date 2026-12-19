using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Instrumentation.SqlClient;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Banking.Api;

/// <summary>Configura la telemetria del laboratori amb un únic transport OTLP/HTTP.</summary>
public static class TelemetryExtensions
{
    /// <summary>Exporta logs, mètriques HTTP i traces HTTP/SQL quan hi ha un receptor configurat.</summary>
    public static void AddBankingTelemetry(this WebApplicationBuilder builder, string version)
    {
        // Sense endpoint, el desenvolupament i les proves locals conserven només els logs habituals.
        var endpoint = builder.Configuration["ElasticAgent:Uri"];
        if (string.IsNullOrWhiteSpace(endpoint)) return;

        var pod = builder.Configuration["POD_NAME"];
        var instance = pod ?? Environment.MachineName;
        var color = builder.Configuration["API_COLOR"] ?? "local";

        // L’exportador Elasticsearch de l’Agent només accepta histogrames amb temporalitat delta.
        builder.Services.Configure<MetricReaderOptions>(options =>
            options.TemporalityPreference = MetricReaderTemporalityPreference.Delta);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddOptions<SqlClientTraceInstrumentationOptions>()
            .Configure<IHttpContextAccessor>((options, accessor) =>
                options.Filter = _ => accessor.HttpContext is null ||
                    accessor.HttpContext.Request.Path.StartsWithSegments("/api"));

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource =>
            {
                resource.AddService("tfg-banking-api", serviceVersion: version, serviceInstanceId: instance)
                    .AddAttributes([new("tfg.color", color)]);
                if (!string.IsNullOrWhiteSpace(pod))
                    resource.AddAttributes([new("k8s.pod.name", pod)]);
            })
            .WithLogging(configureBuilder: null, configureOptions: logging => logging.IncludeFormattedMessage = true)
            .WithMetrics(metrics => metrics.AddMeter("Microsoft.AspNetCore.Hosting")
                .AddView("http.server.active_requests", MetricStreamConfiguration.Drop)
                .AddView("http.server.request.duration", new MetricStreamConfiguration
                {
                    TagKeys = ["http.request.method", "http.route", "http.response.status_code", "error.type"]
                }))
            .WithTracing(tracing => tracing
                // El laboratori conserva totes les traces de negoci per facilitar-ne la comprovació.
                .SetSampler(new AlwaysOnSampler())
                .AddAspNetCoreInstrumentation(options =>
                    options.Filter = context => context.Request.Path.StartsWithSegments("/api"))
                .AddSqlClientInstrumentation())
            // Afegeix /v1/logs, /v1/metrics i /v1/traces a l'URL base.
            .UseOtlpExporter(OtlpExportProtocol.HttpProtobuf, new Uri(endpoint));
    }
}
