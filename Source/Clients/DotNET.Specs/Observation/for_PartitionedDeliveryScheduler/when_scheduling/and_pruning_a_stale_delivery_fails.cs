// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_PartitionedDeliveryScheduler.when_scheduling;

public class and_pruning_a_stale_delivery_fails : given.a_scheduler
{
    readonly WorkFailed _rejectionFailure = new("rejection");
    Exception _error;
    bool _runningFinishedWhenRejectionCompleted;

    protected override int MaxPendingDeliveries => 2;

    async Task Because()
    {
        var running = ScheduleRejectable("a", "running");
        await Started("running");
        var stale = ScheduleRejectable("a", "stale", Now.AddSeconds(5), () => Task.FromException(_rejectionFailure));
        Advance(TimeSpan.FromSeconds(6));

        var successor = ScheduleRejectable("a", "successor");
        _error = await Catch.Exception(() => stale.WaitAsync(_deadline));
        _runningFinishedWhenRejectionCompleted = running.IsCompleted;

        Release("running");
        Release("successor");
        await Task.WhenAll(running, successor).WaitAsync(_deadline);
    }

    [Fact] void should_surface_the_rejection_failure_to_the_caller() => _error.ShouldEqual(_rejectionFailure);
    [Fact] void should_complete_the_rejection_before_the_predecessor_finishes() => _runningFinishedWhenRejectionCompleted.ShouldBeFalse();
    [Fact] void should_skip_the_successor_after_the_rejection_fails() => IndexOf("successor:start").ShouldEqual(-1);
}
