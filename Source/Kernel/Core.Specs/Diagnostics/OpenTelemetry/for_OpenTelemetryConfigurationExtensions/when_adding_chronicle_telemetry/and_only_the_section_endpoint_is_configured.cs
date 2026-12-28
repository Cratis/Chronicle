// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.OpenTelemetry.for_OpenTelemetryConfigurationExtensions.when_adding_chronicle_telemetry;

[Collection(nameof(given.orleans_activity_source_collection))]
public class and_only_the_section_endpoint_is_configured : given.exporters_with_captured_requests
{
    string[] _endpoints;

    void Because() => _endpoints = ExportEverySignal(new() { ["OTEL_EXPORTER_OTLP:Endpoint"] = "http://section.invalid:4318" });

    [Fact] void should_send_every_signal_to_its_path_below_the_section_endpoint() => string.Join(' ', _endpoints).ShouldEqual("http://section.invalid:4318/v1/logs http://section.invalid:4318/v1/metrics http://section.invalid:4318/v1/traces");
}
