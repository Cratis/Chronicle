// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Registrations.Telemetry;

namespace Cratis.Chronicle.Registrations.for_RegistrationTelemetry;

public class when_a_phase_throws : Specification
{
    readonly Meter _meter = new("registration-phase");
    readonly MeterListener _listener = new();
    readonly List<double> _measurements = [];
    RegistrationTelemetry _telemetry;

    void Establish()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter) && instrument.Name == WellKnownMetricNames.RegistrationValidatingDuration)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<double>((_, value, _, _) => _measurements.Add(value));
        _listener.Start();
        _telemetry = new(_meter);
    }

    void Because()
    {
        Catch.Exception(() =>
        {
            using var phase = RegistrationTelemetry.StartPhase(_telemetry, RegistrationKind.ReadModels, RegistrationTelemetry.PhaseName.Validating);
            throw new InvalidOperationException();
        });
    }

    void Destroy()
    {
        _listener.Dispose();
        _meter.Dispose();
    }

    [Fact] void should_record_one_sample_for_the_entered_phase() => _measurements.Count.ShouldEqual(1);
}
