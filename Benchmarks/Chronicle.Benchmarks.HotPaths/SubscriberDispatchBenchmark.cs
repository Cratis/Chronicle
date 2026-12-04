// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using BenchmarkDotNet.Attributes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Benchmarks.HotPaths;

/// <summary>Measures one subscriber dispatch with no storage, transport, or subscriber work.</summary>
[MemoryDiagnoser]
[MedianColumn]
public class SubscriberDispatchBenchmark : IDisposable
{
    readonly Meter _meter = new("Chronicle.SubscriberDispatchBenchmark");
    readonly MeterListener _listener = new();
    readonly IObserverSubscriber _subscriber = new ImmediateSubscriber();
    readonly ObserverSubscriberContext _context = new(null);
    readonly Key _partition = "partition";
    SubscriberCallMeasurement _measurement;

    /// <summary>Gets or sets whether a listener receives the histogram measurement.</summary>
    [Params(false, true)]
    public bool HasListener { get; set; }

    /// <summary>Creates the histogram and optionally attaches a listener before measuring dispatch.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _measurement = new(new SubscriberCallTelemetry(_meter), "store", ObserverType.Reactor);
        if (!HasListener) return;

        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter) && instrument.Name == WellKnownMetricNames.ObserverSubscriberCallDuration)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<double>(static (_, _, _, _) => { });
        _listener.Start();
    }

    /// <summary>Dispatches through the public API without recording.</summary>
    /// <returns>The subscriber's answer.</returns>
    [Benchmark(Baseline = true)]
    public Task<ObserverSubscriberResult> DispatchWithoutTelemetry() => _subscriber.OnNextWithin(TimeSpan.Zero, _partition, [], _context);

    /// <summary>Dispatches through the kernel path that records duration.</summary>
    /// <returns>The subscriber's answer.</returns>
    [Benchmark]
    public Task<ObserverSubscriberResult> DispatchWithTelemetry() =>
        _subscriber.OnNextWithin(TimeSpan.Zero, _partition, [], _context, _measurement, CancellationToken.None);

    /// <summary>Disposes the private meter and listener.</summary>
    [GlobalCleanup]
    public void Dispose()
    {
        _listener.Dispose();
        _meter.Dispose();
        GC.SuppressFinalize(this);
    }

    sealed class ImmediateSubscriber : IObserverSubscriber
    {
        readonly Task<ObserverSubscriberResult> _answer = Task.FromResult(ObserverSubscriberResult.Ok(EventSequenceNumber.First));

        public Task<ObserverSubscriberResult> OnNext(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context) => _answer;
    }
}
