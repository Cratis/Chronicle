// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics.Identifiers;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Sys;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Cratis.Chronicle.Diagnostics.OpenTelemetry;

/// <summary>
/// Extension methods for configuring and adding open telemetry to Cratis.
/// </summary>
public static class OpenTelemetryConfigurationExtensions
{
    const string GeneralOtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";
    const string OtlpSectionEndpointKey = "OTEL_EXPORTER_OTLP:Endpoint";

    /// <summary>
    /// Add Chronicle instrumentation to the <see cref="MeterProviderBuilder"/>.
    /// </summary>
    /// <param name="builder">The <see cref="MeterProviderBuilder"/> to add to.</param>
    /// <returns>The <see cref="MeterProviderBuilder"/> for continuation.</returns>
    public static MeterProviderBuilder AddChronicleInstrumentation(this MeterProviderBuilder builder)
    {
        builder
            .AddMeter(WellKnown.MeterName)
            .AddMeter(Federation.FederationMetrics.MeterName)
            .AddMeter("Microsoft.Orleans")
            .AddMeter("Grpc.AspNetCore.Server");

        return builder;
    }

    /// <summary>
    /// Add Chronicle instrumentation to the <see cref="TracerProviderBuilder"/>, including the Orleans runtime and grain-call sources.
    /// </summary>
    /// <remarks>
    /// Orleans spans are off by default only in <see cref="AddChronicleTelemetry"/>; this overload keeps including them.
    /// </remarks>
    /// <param name="builder">The <see cref="TracerProviderBuilder"/> to add to.</param>
    /// <returns>The <see cref="TracerProviderBuilder"/> for continuation.</returns>
    public static TracerProviderBuilder AddChronicleInstrumentation(this TracerProviderBuilder builder) =>
        builder.AddChronicleInstrumentation(true);

    /// <summary>
    /// Add Chronicle instrumentation, optionally including Orleans runtime and grain-call spans.
    /// </summary>
    /// <param name="builder">The <see cref="TracerProviderBuilder"/> to add to.</param>
    /// <param name="orleansTracing">Whether to export Orleans spans. <see cref="AddChronicleTelemetry"/> passes the kernel configuration value, which defaults to false.</param>
    /// <returns>The <see cref="TracerProviderBuilder"/> for continuation.</returns>
    public static TracerProviderBuilder AddChronicleInstrumentation(this TracerProviderBuilder builder, bool orleansTracing)
    {
        builder.AddSource(ChronicleActivity.SourceName);
        if (orleansTracing) builder.AddSource(OrleansActivitySources.All);

        return builder;
    }

    /// <summary>
    /// Sets up open telemetry for Cratis.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/>.</param>
    /// <param name="configuration">The <see cref="IConfiguration"/> to use.</param>
    /// <param name="serviceName">The name of the service exposed on Open Telemetry.</param>
    /// <returns>The builder for continuation.</returns>
    public static IServiceCollection AddChronicleTelemetry(this IServiceCollection services, IConfiguration configuration, string serviceName = "Chronicle")
    {
        var chronicle = configuration.GetSection(ChronicleOptions.SectionPath).Get<ChronicleOptions>() ?? new();
        if (!chronicle.Telemetry.OrleansTracing) services.AddHostedService<OrleansTraceContextPropagation>();

        var otlpOptions = configuration.GetSection("OTEL_EXPORTER_OTLP").Get<OtlpExporterOptions>();
        MaybeSetHttp2Unencrypted(otlpOptions);

        var otelBuilder = services.AddOpenTelemetry();

        otelBuilder.ConfigureResource(resources => resources.AddService(serviceName, serviceVersion: KernelVersion.ParseVersion(KernelVersion.InformationalVersion)))
            .WithLogging(logger =>
            {
                if (HasOtlpEndpoint(configuration, "LOGS")) logger.AddOtlpExporter(options => UseConfiguredOtlpEndpoint(options, configuration, "LOGS"));
            })
            .WithTracing(tracing =>
            {
                var tracingBuilder = tracing
                    .AddChronicleInstrumentation(chronicle.Telemetry.OrleansTracing)
                    .AddProcessor(new IdentifierSpanProcessor())
                    .AddHttpClientInstrumentation()
                    .AddAspNetCoreInstrumentation(options => options.Filter = context =>
                        ServerRequestTraceFilter.ShouldTrace(chronicle.HealthCheckEndpoint, context.Request.Path.Value));

                if (chronicle.Telemetry.GrpcClientTracing)
                {
                    tracingBuilder.AddGrpcClientInstrumentation();
                }

                if (HasOtlpEndpoint(configuration, "TRACES")) tracingBuilder.AddOtlpExporter(options => UseConfiguredOtlpEndpoint(options, configuration, "TRACES"));
            })
                .WithMetrics(metrics =>
            {
                // Reduce pre-allocated MetricPoint arrays from the SDK default of 2000 to Telemetry:MetricSeriesLimit,
                // 500 unless configured. The SDK default causes ~25 MB of committed memory at startup for all instruments.
                // The limit applies per instrument. Chronicle's observer instruments carry one series per observer
                // in each event store, namespace and event sequence, and never one per partition or event source.
                // Under cumulative temporality a series keeps its slot until the process stops, so an instrument's series
                // count is the number of observers it ever reported while the process ran: the failure counters and the
                // abnormal-only gauges hold the observers that were ever failing, the successful observations counter
                // holds every observer that delivered anything. Raise the limit before that number is reached: the SDK
                // folds the excess into an overflow series that has none of the tags, only otel.metric.overflow=true,
                // so it cannot be attributed.
                // Do not add a second view for a single instrument: every view that matches an instrument produces
                // its own stream for it, so the instrument would be exported twice. Change this one view instead.
                metrics
                    .AddView("*", new MetricStreamConfiguration { CardinalityLimit = chronicle.Telemetry.EffectiveMetricSeriesLimit })
                    .AddChronicleInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddAspNetCoreInstrumentation()
                    .AddRuntimeInstrumentation();

                if (HasOtlpEndpoint(configuration, "METRICS")) metrics.AddOtlpExporter(options => UseConfiguredOtlpEndpoint(options, configuration, "METRICS"));
            });
        return services;
    }

    /// <summary>
    /// Gets whether an OTLP endpoint is configured for a signal, in which case the OTLP exporter for it is added.
    /// </summary>
    /// <param name="configuration">The <see cref="IConfiguration"/> to read the OTLP settings from.</param>
    /// <param name="signal">The signal, one of TRACES, METRICS or LOGS.</param>
    /// <param name="environment">Reads an environment variable. Defaults to the process environment.</param>
    /// <returns>True when the general or the signal specific OTLP endpoint is set to a non-blank value.</returns>
    internal static bool HasOtlpEndpoint(IConfiguration configuration, string signal, Func<string, string?>? environment = default)
    {
        string[] keys = [GeneralOtlpEndpointKey, SignalOtlpEndpointKey(signal), OtlpSectionEndpointKey];
        return keys.Any(_ => GetSetting(configuration, _, environment) is not null);
    }

    /// <summary>
    /// Points an exporter at the endpoint configured for its signal, when the exporter does not read that setting itself.
    /// </summary>
    /// <param name="options">The <see cref="OtlpExporterOptions"/> of the exporter for the signal.</param>
    /// <param name="configuration">The <see cref="IConfiguration"/> to read the OTLP settings from.</param>
    /// <param name="signal">The signal, one of TRACES, METRICS or LOGS.</param>
    /// <remarks>
    /// An exporter added for one signal reads only the general endpoint. The signal's own endpoint wins over it and is used
    /// exactly as given; the section endpoint is a base address used only when neither is set, like the general one.
    /// </remarks>
    static void UseConfiguredOtlpEndpoint(OtlpExporterOptions options, IConfiguration configuration, string signal)
    {
        if (GetSetting(configuration, SignalOtlpEndpointKey(signal)) is { } signalEndpoint)
        {
            if (Uri.TryCreate(signalEndpoint, UriKind.Absolute, out var endpoint)) options.Endpoint = endpoint;
            return;
        }

        if (GetSetting(configuration, GeneralOtlpEndpointKey) is null &&
            Uri.TryCreate(GetSetting(configuration, OtlpSectionEndpointKey), UriKind.Absolute, out var baseEndpoint))
        {
            options.Endpoint = options.Protocol == OtlpExportProtocol.HttpProtobuf
                ? new($"{baseEndpoint.AbsoluteUri.TrimEnd('/')}/v1/{signal.ToLowerInvariant()}")
                : baseEndpoint;
        }
    }

    static string SignalOtlpEndpointKey(string signal) => $"OTEL_EXPORTER_OTLP_{signal}_ENDPOINT";

    static string? GetSetting(IConfiguration configuration, string key, Func<string, string?>? environment = default)
    {
        environment ??= Environment.GetEnvironmentVariable;
        string?[] values = [configuration[key], environment(key.Replace(":", "__"))];
        return Array.Find(values, _ => !string.IsNullOrWhiteSpace(_));
    }

    static void MaybeSetHttp2Unencrypted(OtlpExporterOptions? options)
    {
        var endpoint = options?.Endpoint.ToString() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(endpoint) ||
            (Uri.TryCreate(endpoint, UriKind.RelativeOrAbsolute, out var otlpEndpoint) && otlpEndpoint.Scheme.Equals("http")))
        {
            AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);
        }
    }
}
