// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Observation.for_ObserverMetrics.given;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Cratis.Chronicle.Diagnostics.OpenTelemetry.given;

public class exporters_with_captured_requests : Specification
{
    CapturingHttpMessageHandler _handler;
    HttpClient _client;

    void Establish()
    {
        _handler = new();
        _client = new(_handler);
    }

    void Destroy() => _client.Dispose();

    protected string[] ExportEverySignal(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddChronicleTelemetry(configuration)
            .PostConfigureAll<OtlpExporterOptions>(options =>
            {
                options.Protocol = OtlpExportProtocol.HttpProtobuf;
                options.HttpClientFactory = () => _client;
            })
            .BuildServiceProvider();
        var traces = services.GetRequiredService<TracerProvider>();
        var metrics = services.GetRequiredService<MeterProvider>();
        var logs = services.GetRequiredService<LoggerProvider>();

        ChronicleActivity.Source.StartActivity("probe")?.Stop();
        LoggerMessage.Define(LogLevel.Critical, default, "probe")(services.GetRequiredService<ILoggerFactory>().CreateLogger("probe"), null);
        traces.ForceFlush(10_000);
        metrics.ForceFlush(10_000);
        logs.ForceFlush(10_000);

        return _handler.Snapshot().Select(_ => _.Uri!.AbsoluteUri).Distinct().Order().ToArray();
    }
}
