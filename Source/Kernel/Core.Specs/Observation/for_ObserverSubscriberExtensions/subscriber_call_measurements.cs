// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

sealed class subscriber_call_measurements : IDisposable
{
    readonly Meter _meter = new("SubscriberCallSpecs");
    readonly MeterListener _listener = new();

    internal subscriber_call_measurements(bool throw_on_measurement = false)
    {
        Measurement = new(new SubscriberCallTelemetry(_meter), "spec-store", ObserverType.Reactor);
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter) && instrument.Name == WellKnownMetricNames.ObserverSubscriberCallDuration)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<double>((instrument, duration, tags, _) =>
        {
            Measurements.Add(new(instrument.Unit, duration, tags.ToArray().ToDictionary()));
            if (throw_on_measurement) throw new InvalidOperationException();
        });
        _listener.Start();
    }

    internal SubscriberCallMeasurement Measurement { get; }
    internal List<measurement> Measurements { get; } = [];
    internal IEnumerable<object?> Outcomes => Measurements.Select(_ => _.Tags[WellKnownTelemetryAttributes.ObserverSubscriberCallOutcome]);

    public void Dispose()
    {
        _listener.Dispose();
        _meter.Dispose();
    }

    internal sealed record measurement(string? Unit, double Duration, Dictionary<string, object?> Tags);
}
