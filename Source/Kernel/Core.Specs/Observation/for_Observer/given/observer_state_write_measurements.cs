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
    readonly ConcurrentQueue<(string Instrument, string Tag, long Count)> _measurements = new();

    public observer_state_write_measurements()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (string.Equals(instrument.Name, WellKnownMetricNames.ObserverStateWrites, StringComparison.Ordinal) ||
                string.Equals(instrument.Name, WellKnownMetricNames.ObserverStateDirectWrites, StringComparison.Ordinal))
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((instrument, count, tags, _) =>
        {
            if (!_capturing.Value) return;
            var key = instrument.Name == WellKnownMetricNames.ObserverStateWrites ? "cause" : "kind";
            foreach (var tag in tags)
            {
                if (tag.Key == key && tag.Value is string value) _measurements.Enqueue((instrument.Name, value, count));
            }
        });
        _listener.Start();
    }

    public IReadOnlyList<string> SnapshotCauses => ValuesFor(WellKnownMetricNames.ObserverStateWrites);

    public IReadOnlyList<string> DirectWriteKinds => ValuesFor(WellKnownMetricNames.ObserverStateDirectWrites);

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

    public void Dispose() => _listener.Dispose();

    string[] ValuesFor(string instrument) => _measurements.Where(_ => _.Instrument == instrument).SelectMany(_ => Enumerable.Repeat(_.Tag, (int)_.Count)).ToArray();
}
