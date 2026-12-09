// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_PartitionedDeliveryScheduler.when_scheduling;

public class and_the_bound_contains_stale_work : given.a_scheduler
{
    protected override int MaxPendingDeliveries => 3;

    async Task Because()
    {
        var running = ScheduleRejectable("a", "running", Now.AddSeconds(5));
        await Started("running");
        var firstRejection = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondRejection = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStale = ScheduleRejectable("a", "stale1", Now.AddSeconds(5), () => Signal(firstRejection));
        var secondStale = ScheduleRejectable("a", "stale2", Now.AddSeconds(5), () => Signal(secondRejection));
        Advance(TimeSpan.FromSeconds(6));

        var successor = ScheduleRejectable("a", "successor");
        var independent = ScheduleRejectable("b", "independent");
        await Task.WhenAll(firstRejection.Task, secondRejection.Task, Started("independent")).WaitAsync(_deadline);

        Release("stale1");
        Release("stale2");
        Release("successor");
        Release("independent");
        Release("running");
        await Task.WhenAll(running, firstStale, secondStale, successor, independent).WaitAsync(_deadline);
    }

    [Theory]
    [InlineData("stale1")]
    [InlineData("stale2")]
    void should_reject_each_stale_attempt_once(string name) => RejectedWith(name).ShouldEqual([DeliveryRejection.Stale]);

    [Fact] void should_not_run_the_pruned_attempts() => new[] { "stale1:start", "stale2:start" }.Select(IndexOf).ShouldEqual([-1, -1]);
    [Fact] void should_leave_running_work_alone_even_after_its_deadline() => RejectedWith("running").ShouldBeEmpty();
    [Fact] void should_use_the_freed_capacity_without_waiting_for_the_running_partition() => IndexOf("running:end").ShouldBeGreaterThan(IndexOf("independent:start"));
    [Fact] void should_run_the_same_partition_successor_after_the_running_attempt() => IndexOf("successor:start").ShouldBeGreaterThan(IndexOf("running:end"));

    static Task Signal(TaskCompletionSource completion)
    {
        completion.SetResult();
        return Task.CompletedTask;
    }
}
