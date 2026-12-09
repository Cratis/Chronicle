// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_PartitionedDeliveryScheduler.when_scheduling;

public class and_stale_deliveries_are_repeatedly_pruned_behind_a_hung_handler : given.a_scheduler
{
    int _peakLinkedDeliveries;
    Task _running;

    protected override int MaxPendingDeliveries => 2;

    async Task Because()
    {
        _running = ScheduleRejectable("a", "running");
        await Started("running");
        var queued = ScheduleRejectable("a", "stale0", Now.AddSeconds(5));
        for (var i = 1; i <= 32; i++)
        {
            Advance(TimeSpan.FromSeconds(6));
            var expired = queued;
            queued = i % 2 == 0
                ? ScheduleRejectable("a", $"stale{i}", Now.AddSeconds(5))
                : ScheduleRejectableBarrier($"stale{i}", Now.AddSeconds(5), () => Task.CompletedTask);
            await expired.WaitAsync(_deadline);
            _peakLinkedDeliveries = Math.Max(_peakLinkedDeliveries, LinkedDeliveryCount);
        }
    }

    [Fact] void should_retain_only_the_running_delivery_and_its_current_successor() => _peakLinkedDeliveries.ShouldEqual(2);
    [Fact] void should_complete_the_pruned_deliveries_without_releasing_the_handler() => _running.IsCompleted.ShouldBeFalse();
}
