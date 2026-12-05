// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.for_MetricSet;

public class when_recording_a_counter_without_a_legacy_name : given.a_metric_listener
{
    void Because()
    {
        foreach (var names in new[] { MetricNames.Legacy, MetricNames.Convention, MetricNames.Both })
        {
            var metrics = new MetricSet(_meter, names, [new(WellKnownTelemetryAttributes.EventStoreNamespace, "tenant")]);
            var counter = metrics.ConventionOnlyCounter<long>(
                WellKnownMetricNames.RegistrationOutcomes,
                WellKnownMetricNames.RegistrationOutcomesUnit,
                "Registration outcomes",
                WellKnownTelemetryAttributes.RegistrationKind,
                WellKnownTelemetryAttributes.RegistrationOutcome);
            counter.Record(1, "projections", "applied");
        }
    }

    [Fact] void should_publish_the_convention_name_in_every_mode() => _measurements.Select(measurement => measurement.Name).ShouldEqual(Enumerable.Repeat(WellKnownMetricNames.RegistrationOutcomes, 3));
    [Fact] void should_record_once_per_mode() => _measurements.Select(measurement => measurement.Value).ShouldEqual([1d, 1d, 1d]);
    [Fact] void should_use_the_registration_unit() => _instruments.TrueForAll(instrument => instrument.Unit == WellKnownMetricNames.RegistrationOutcomesUnit).ShouldBeTrue();
    [Fact] void should_only_use_convention_tags_in_every_mode() => _measurements.TrueForAll(measurement => measurement.Tags.SequenceEqual(
    [
        new(WellKnownTelemetryAttributes.EventStoreNamespace, "tenant"),
        new(WellKnownTelemetryAttributes.RegistrationKind, "projections"),
        new(WellKnownTelemetryAttributes.RegistrationOutcome, "applied")
    ])).ShouldBeTrue();
}
