// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public sealed class observer_state_write_measurements : IDisposable
{
    readonly AsyncLocal<bool> _capturing = new();
    readonly MeterListener _listener = new();
    readonly Meter _meter = new("ObserverStateWriteSpecs");
    readonly ConcurrentQueue<(string Instrument, string Tag, long Count)> _measurements = new();
    readonly MetricNames _names;
    readonly string _snapshotName;
    readonly string _directWriteName;

    public observer_state_write_measurements(MetricNames names = MetricNames.Convention)
    {
        _names = names;
        _snapshotName = names == MetricNames.Legacy ? "chronicle-observer-state-writes" : WellKnownMetricNames.ObserverStateWrites;
        _directWriteName = names == MetricNames.Legacy ? "chronicle-observer-state-direct-writes" : WellKnownMetricNames.ObserverStateDirectWrites;
        var causeKey = names == MetricNames.Legacy ? "StateWriteCause" : WellKnownTelemetryAttributes.ObserverStateWriteCause;
        var kindKey = names == MetricNames.Legacy ? "StateWriteKind" : WellKnownTelemetryAttributes.ObserverStateWriteKind;
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter == _meter) listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<long>((instrument, count, tags, _) =>
        {
            var key = instrument.Name == _snapshotName ? causeKey : kindKey;
            Record(instrument.Name, count, tags, key);
        });
        _listener.Start();
    }

    public IReadOnlyList<string> SnapshotCauses => ValuesFor(_snapshotName);

    public IReadOnlyList<string> DirectWriteKinds => ValuesFor(_directWriteName);

    internal MetricSet CreateMetricSet() => new(_meter, _names);

    public async Task Capture(Func<Task> action)
    {
        _capturing.Value = true;
        try
        {
            await action();
        }
        finally
        {
            _capturing.Value = false;
        }
    }

    public void Dispose()
    {
        _listener.Dispose();
        _meter.Dispose();
    }

    void Record(string instrument, long count, ReadOnlySpan<KeyValuePair<string, object?>> tags, string key)
    {
        if (!_capturing.Value) return;
        foreach (var tag in tags)
        {
            if (tag.Key == key && tag.Value is string value) _measurements.Enqueue((instrument, value, count));
        }
    }

    string[] ValuesFor(string instrument) => _measurements.Where(_ => _.Instrument == instrument).SelectMany(_ => Enumerable.Repeat(_.Tag, (int)_.Count)).ToArray();
}
