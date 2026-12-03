// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Sys;
using Cratis.Metrics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Diagnostics.OpenTelemetry.for_OpenTelemetryConfigurationExtensions.when_adding_chronicle_telemetry;

public class and_collecting_build_info : Specification
{
    [Theory]
    [InlineData(MetricNames.Legacy)]
    [InlineData(MetricNames.Convention)]
    [InlineData(MetricNames.Both)]
    void should_report_one_series_with_the_kernel_version_and_commit(MetricNames mode)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{ChronicleOptions.SectionPath}:Telemetry:MetricNames"] = mode.ToString()
        }).Build();
        using var services = new ServiceCollection().AddSingleton<IConfiguration>(configuration)
            .AddChronicleTelemetry(configuration).AddChronicleMeters().BuildServiceProvider();
        var meter = services.GetRequiredKeyedService<IMeter<StartupMetrics>>(WellKnown.MeterName).ActualMeter;
        services.GetRequiredService<StartupMetrics>();

        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, current) =>
        {
            if (ReferenceEquals(instrument.Meter, meter) && instrument.Name == WellKnownMetricNames.BuildInfo)
            {
                current.EnableMeasurementEvents(instrument);
            }
        };
        var measurements = new List<(int Value, KeyValuePair<string, object?>[] Tags)>();
        listener.SetMeasurementEventCallback<int>((_, value, tags, _) => measurements.Add((value, tags.ToArray())));
        listener.Start();
        listener.RecordObservableInstruments();

        var sample = measurements.Single();
        sample.Value.ShouldEqual(1);
        sample.Tags.Length.ShouldEqual(2);
        sample.Tags.Single(_ => _.Key == WellKnownTelemetryAttributes.BuildVersion).Value
            .ShouldEqual(KernelVersion.ParseVersion(KernelVersion.InformationalVersion));
        sample.Tags.Single(_ => _.Key == WellKnownTelemetryAttributes.BuildCommit).Value
            .ShouldEqual(KernelVersion.ParseCommitSha(KernelVersion.InformationalVersion));
    }
}
