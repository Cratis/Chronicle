// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.OpenTelemetry.for_OpenTelemetryConfigurationExtensions.when_adding_chronicle_telemetry;

[Collection(nameof(given.orleans_activity_source_collection))]
public class and_each_signal_has_its_own_endpoint : given.exporters_with_captured_requests
{
    string[] _endpoints;

    void Because() => _endpoints = ExportEverySignal(new()
    {
        ["OTEL_EXPORTER_OTLP_ENDPOINT"] = "http://general.invalid:4318",
        ["OTEL_EXPORTER_OTLP_LOGS_ENDPOINT"] = "http://logs.invalid:4318/ingest",
        ["OTEL_EXPORTER_OTLP_METRICS_ENDPOINT"] = "http://metrics.invalid:4318/ingest",
        ["OTEL_EXPORTER_OTLP_TRACES_ENDPOINT"] = "http://traces.invalid:4318/ingest"
    });

    [Fact] void should_send_each_signal_to_exactly_its_own_endpoint() => string.Join(' ', _endpoints).ShouldEqual("http://logs.invalid:4318/ingest http://metrics.invalid:4318/ingest http://traces.invalid:4318/ingest");
}
