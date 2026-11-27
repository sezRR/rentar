using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Rentar.Shared.Infrastructure.Persistence;
using System;

namespace Rentar.Api.Observability;

public static class ObservabilityExtensions
{
    private const string LivePath = "/health/live";
    private const string ReadyPath = "/health/ready";
    private const string ReadyTag = "ready";

    extension(WebApplicationBuilder builder)
    {
        /// <summary>
        /// OpenTelemetry logs, metrics and traces of requests, outgoing HTTP calls and database commands, and the health
        /// checks <see cref="MapHealthEndpoints"/> answers with. Telemetry is exported over OTLP only when a collector is
        /// configured through the standard <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> (and other <c>OTEL_*</c>) settings.
        /// </summary>
        public WebApplicationBuilder AddObservability()
        {
            builder.Logging.AddOpenTelemetry(logging =>
            {
                logging.IncludeFormattedMessage = true;
                logging.IncludeScopes = true;
            });

            var telemetry = builder.Services.AddOpenTelemetry()
                .ConfigureResource(resource => resource.AddService(builder.Environment.ApplicationName))
                .WithMetrics(metrics => metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddNpgsqlInstrumentation())
                .WithTracing(tracing => tracing
                    // Probes call the health endpoints every few seconds; their traces would bury the real ones.
                    .AddAspNetCoreInstrumentation(options => options.Filter = context => !context.Request.Path.StartsWithSegments("/health"))
                    .AddHttpClientInstrumentation()
                    .AddNpgsql());

            if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            {
                telemetry.UseOtlpExporter();
            }

            builder.Services.AddHealthChecks()
                .AddCheck<DatabaseHealthCheck>("database", tags: [ReadyTag], timeout: TimeSpan.FromSeconds(5));

            return builder;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>
        /// <c>/health/live</c> answers 200 while the process serves requests, and runs no checks; <c>/health/ready</c>
        /// answers 200 only while the database is reachable, and 503 otherwise. Both answer only <c>Healthy</c> or
        /// <c>Unhealthy</c>, so they reveal nothing and need no token.
        /// </summary>
        public WebApplication MapHealthEndpoints()
        {
            app.MapHealthChecks(LivePath, new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
            app.MapHealthChecks(ReadyPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) }).AllowAnonymous();
            return app;
        }
    }
}
