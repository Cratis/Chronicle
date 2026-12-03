// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

sealed class TelemetryMeasurements : IDisposable
{
    readonly MeterListener _listener = new();
    readonly ConcurrentQueue<Sample> _samples = new();

    public TelemetryMeasurements(Meter meter)
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter == meter)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.SetMeasurementEventCallback<int>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.Start();
    }

    public Sample[] For(string name) => _samples.Where(sample => sample.Name == name).ToArray();

    public void RefreshGauges() => _listener.RecordObservableInstruments();

    public void Clear() => _samples.Clear();

    public void Dispose() => _listener.Dispose();

    void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags) =>
        _samples.Enqueue(new(instrument.Name, value, tags.ToArray().ToDictionary()));

    internal record Sample(string Name, double Value, Dictionary<string, object?> Tags);
}
