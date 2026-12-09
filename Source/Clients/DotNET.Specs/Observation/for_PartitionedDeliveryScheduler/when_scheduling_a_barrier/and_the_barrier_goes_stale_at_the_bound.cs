// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_PartitionedDeliveryScheduler.when_scheduling_a_barrier;

public class and_the_barrier_goes_stale_at_the_bound : given.a_scheduler
{
    bool _drainedDuringRejection;

    protected override int MaxPendingDeliveries => 2;

    async Task Because()
    {
        var running = ScheduleRejectable("a", "running");
        await Started("running");
        var rejecting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRejection = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barrier = ScheduleRejectableBarrier("barrier", Now.AddSeconds(5), Reject);
        Advance(TimeSpan.FromSeconds(6));
        var successor = ScheduleRejectable("b", "successor");
        await rejecting.Task.WaitAsync(_deadline);

        Release("barrier");
        Release("running");
        Release("successor");
        await Task.WhenAll(running, successor).WaitAsync(_deadline);

        var drain = Drain();
        _drainedDuringRejection = drain.IsCompleted;
        releaseRejection.SetResult();
        await Task.WhenAll(barrier, drain).WaitAsync(_deadline);

        Task Reject()
        {
            rejecting.SetResult();
            return releaseRejection.Task;
        }
    }

    [Fact] void should_not_run_the_pruned_barrier() => IndexOf("barrier:start").ShouldEqual(-1);
    [Fact] void should_reject_the_barrier_once() => RejectedWith("barrier").ShouldEqual([DeliveryRejection.Stale]);
    [Fact] void should_keep_later_partitions_behind_the_barriers_predecessor() => IndexOf("successor:start").ShouldBeGreaterThan(IndexOf("running:end"));
    [Fact] void should_await_the_prune_rejection_when_draining() => _drainedDuringRejection.ShouldBeFalse();
}
