// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Diagnostics;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;

namespace Orleans.Hosting.for_ChronicleServerStartupTask.given;

public class a_startup_task_with_metrics : a_startup_task
{
    ServiceProvider _services;
    Meter _meter;

    private protected override StartupMetrics CreateStartupMetrics()
    {
        _services = new ServiceCollection().AddChronicleMeters().BuildServiceProvider();
        _meter = _services.GetRequiredKeyedService<IMeter<StartupMetrics>>(WellKnown.MeterName).ActualMeter;
        return _services.GetRequiredService<StartupMetrics>();
    }

    void Destroy() => _services.Dispose();

    protected IReadOnlyList<Sample> Collect()
    {
        var samples = new List<Sample>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, current) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter)) current.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => samples.Add(new(instrument.Name, value, tags.ToArray())));
        listener.SetMeasurementEventCallback<int>((instrument, value, tags, _) => samples.Add(new(instrument.Name, value, tags.ToArray())));
        listener.Start();
        listener.RecordObservableInstruments();
        return samples;
    }

    protected void ShouldNotReportBackgroundWork()
    {
        var samples = Collect();
        samples.Where(_ => _.Instrument == WellKnownMetricNames.StartupBackgroundDuration || _.Instrument == WellKnownMetricNames.StartupBackgroundUnits).ShouldBeEmpty();
        samples.Single(_ => _.Instrument == WellKnownMetricNames.StartupCompleted).Value.ShouldEqual(1d);
        samples.Count(_ => _.Instrument == WellKnownMetricNames.StartupDuration).ShouldEqual(1);
        samples.Count(_ => _.Instrument == WellKnownMetricNames.StartupPhaseDuration).ShouldEqual(5);
    }

    protected sealed record Sample(string Instrument, double Value, IReadOnlyList<KeyValuePair<string, object?>> Tags)
    {
        public bool IsTagged(string key, string value) => Tags.Count == 1 && Tags[0].Key == key && Tags[0].Value as string == value;
    }
}
