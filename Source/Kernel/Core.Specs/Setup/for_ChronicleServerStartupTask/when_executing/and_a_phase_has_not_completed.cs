// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_a_phase_has_not_completed : given.a_startup_task_with_metrics
{
    Exception _error;

    void Establish() => _systemNamespaces.EnsureDefault().Returns(Task.FromException(new InvalidOperationException()));

    async Task Because() => _error = await Catch.Exception(() => ExecuteStartup());

    [Fact] void should_fail_startup() => _error.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_report_startup_as_not_completed() => Collect().Single(_ => _.Instrument == WellKnownMetricNames.StartupCompleted).Value.ShouldEqual(0d);
    [Fact] void should_not_report_the_total() => Collect().Where(_ => _.Instrument == WellKnownMetricNames.StartupDuration).ShouldBeEmpty();

    [Fact]
    void should_only_report_the_phase_that_completed() =>
        Collect().Single(_ => _.Instrument == WellKnownMetricNames.StartupPhaseDuration)
            .IsTagged(WellKnownTelemetryAttributes.StartupPhase, "Admission").ShouldBeTrue();
}
