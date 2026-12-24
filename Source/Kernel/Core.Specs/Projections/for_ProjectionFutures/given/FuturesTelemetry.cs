// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Metrics;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.given;

public sealed class FuturesTelemetry : IDisposable
{
    readonly System.Diagnostics.Metrics.Meter _meter = new(WellKnown.MeterName);
    readonly MeterListener _listener = new();
    readonly List<Reading> _readings = [];

    public FuturesTelemetry()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter)) listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.SetMeasurementEventCallback<int>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.Start();
        Metrics = new(new Meter<ProjectionFuturesMetrics>(_meter), new Clock());
    }

    public static DateTimeOffset Now { get; } = DateTimeOffset.UnixEpoch.AddMinutes(5);

    public static ProjectionFuturesKey Key { get; } = new("projection", "store", "namespace");

    public ProjectionFuturesMetrics Metrics { get; }

    public Reading[] Readings(string name) => _readings.Where(reading => reading.Name == name).ToArray();

    public static void AssertIdentity(Reading reading, ProjectionFuturesKey key, string? extraTag = null, string? extraValue = null)
    {
        reading.Tags.Count.ShouldEqual(extraTag is null ? 3 : 4);
        reading.Tags["cratis.event_store.name"].ShouldEqual(key.EventStore.Value);
        reading.Tags["cratis.event_store.namespace"].ShouldEqual(key.Namespace.Value);
        reading.Tags["cratis.chronicle.projection.id"].ShouldEqual(key.ProjectionId.Value);
        if (extraTag is not null) reading.Tags[extraTag].ShouldEqual(extraValue);
    }

    public void Dispose()
    {
        _listener.Dispose();
        _meter.Dispose();
    }

    void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags) =>
        _readings.Add(new(instrument.Name, value, tags.ToArray().ToDictionary()));

    public sealed record Reading(string Name, double Value, IReadOnlyDictionary<string, object?> Tags);

    internal sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
