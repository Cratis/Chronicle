// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_a_store_cannot_warm_up : given.a_startup_task_with_metrics
{
    [Theory]
    [InlineData(true, 1d, 0d, 5d)]
    [InlineData(false, 0d, 1d, 155d)]
    async Task should_report_the_final_outcome(bool recovers, double completed, double failed, double duration)
    {
        var attempts = 0;
        _namespaces.EnsureDefault().Returns(_ => recovers && ++attempts > 1
            ? Task.CompletedTask
            : Task.FromException(new IOException()));

        await Execute();

        var samples = Collect();
        samples.Single(_ => _.Instrument == WellKnownMetricNames.StartupBackgroundDuration).Value.ShouldEqual(duration);
        samples.Single(_ => _.Instrument == WellKnownMetricNames.StartupDuration).Value.ShouldEqual(0d);
        var units = samples.Where(_ => _.Instrument == WellKnownMetricNames.StartupBackgroundUnits).ToArray();
        units.Length.ShouldEqual(2);
        units.Single(_ => _.IsTagged(WellKnownTelemetryAttributes.StartupBackgroundOutcome, "completed")).Value.ShouldEqual(completed);
        units.Single(_ => _.IsTagged(WellKnownTelemetryAttributes.StartupBackgroundOutcome, "failed")).Value.ShouldEqual(failed);
    }
}
