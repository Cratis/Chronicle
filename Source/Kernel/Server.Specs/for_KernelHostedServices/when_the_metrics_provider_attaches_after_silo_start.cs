// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics.OpenTelemetry;
using OpenTelemetry;
using OpenTelemetry.Metrics;

namespace Cratis.Chronicle.Server.for_KernelHostedServices;

public class when_the_metrics_provider_attaches_after_silo_start : given.a_silo_with_memory_metrics
{
    bool _flushed;
    string[] _measuredInstruments;

    async Task Because()
    {
        await StartSilo();

        var exporter = new collecting_exporter();
        using var metricsProvider = Sdk.CreateMeterProviderBuilder()
            .AddChronicleInstrumentation()
            .AddView(instrument => ReferenceEquals(instrument.Meter, _meter) ? null : MetricStreamConfiguration.Drop)
            .AddReader(new BaseExportingMetricReader(exporter))
            .Build();
        _flushed = metricsProvider.ForceFlush(10_000);
        _measuredInstruments = [.. exporter.MeasuredInstruments];
    }

    [Fact] void should_complete_explicit_collection() => _flushed.ShouldBeTrue();

    [Theory]
    [InlineData("working_set")]
    [InlineData("allocated")]
    public void should_collect_a_process_measurement_from_the_already_started_silo(string suffix) =>
        _measuredInstruments.ShouldContain(MemoryPrefix + suffix);

    sealed class collecting_exporter : BaseExporter<Metric>
    {
        public List<string> MeasuredInstruments { get; } = [];

        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
            {
                if (metric.GetMetricPoints().GetEnumerator().MoveNext())
                {
                    MeasuredInstruments.Add(metric.Name);
                }
            }

            return ExportResult.Success;
        }
    }
}
