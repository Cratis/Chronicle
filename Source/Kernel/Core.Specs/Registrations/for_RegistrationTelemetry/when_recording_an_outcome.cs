// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Registrations.Telemetry;

namespace Cratis.Chronicle.Registrations.for_RegistrationTelemetry;

public class when_recording_an_outcome : Specification
{
    readonly Meter _meter = new("registration-outcome");
    readonly MeterListener _listener = new();
    readonly List<KeyValuePair<string, object?>[]> _tags = [];
    RegistrationTelemetry _telemetry;

    void Establish()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter) && instrument.Name == WellKnownMetricNames.RegistrationOutcomes)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, _, tags, _) => _tags.Add(tags.ToArray()));
        _listener.Start();
        _telemetry = new(_meter);
    }

    void Because()
    {
        _telemetry.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Applied);
        _telemetry.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Applied);
    }

    void Destroy()
    {
        _listener.Dispose();
        _meter.Dispose();
    }

    [Fact] void should_only_tag_the_kind_and_outcome() => _tags[0].ShouldEqual(new KeyValuePair<string, object?>[]
    {
        new(WellKnownTelemetryAttributes.RegistrationKind, "projections"),
        new(WellKnownTelemetryAttributes.RegistrationOutcome, "applied")
    });

    [Fact] void should_use_the_same_series_for_every_event_store() => _tags[^1].ShouldEqual(_tags[0]);
}
