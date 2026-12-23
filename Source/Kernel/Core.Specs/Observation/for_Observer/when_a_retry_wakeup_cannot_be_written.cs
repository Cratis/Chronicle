// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_retry_wakeup_cannot_be_written : given.an_observer_with_subscription
{
    const string Partition = "partition";
    readonly InvalidOperationException _writeError = new("Reminder write failed");

    [Theory]
    [InlineData(Outcome.NotRecovered, 0)]
    [InlineData(Outcome.FailedAgain, 0)]
    [InlineData(Outcome.Deferred, 0)]
    [InlineData(Outcome.FailedAgain, 600)]
    public async Task should_keep_the_other_wakeup_so_the_partition_is_retried(Outcome outcome, int writeCoalescingInterval)
    {
        var (canonical, shared) = await FailWithoutAnyWakeup(writeCoalescingInterval);
        var (broken, other) = writeCoalescingInterval == 0 ? (canonical, shared) : (shared, canonical);
        BreakWritesOf(broken);

        await Report(outcome);

        (await _observer.GetReminder(broken)).ShouldBeNull();
        (await _observer.GetReminder(other)).ShouldNotBeNull();
        _failedPartitionsStorage.State.Partitions.Count().ShouldEqual(1);
    }

    [Theory]
    [InlineData(Outcome.NotRecovered, 0)]
    [InlineData(Outcome.FailedAgain, 0)]
    [InlineData(Outcome.Deferred, 0)]
    [InlineData(Outcome.FailedAgain, 600)]
    public async Task should_surface_the_first_error_when_neither_can_be_written(Outcome outcome, int writeCoalescingInterval)
    {
        var (canonical, shared) = await FailWithoutAnyWakeup(writeCoalescingInterval);
        var (first, second) = writeCoalescingInterval == 0 ? (canonical, shared) : (shared, canonical);
        BreakWritesOf(first);
        BreakWritesOf(second, new InvalidOperationException("Other write failed"));

        var error = await Cratis.Specifications.Catch.Exception(() => Report(outcome));

        ReferenceEquals(error, _writeError).ShouldBeTrue();
    }

    async Task<(string Canonical, string Shared)> FailWithoutAnyWakeup(int writeCoalescingInterval)
    {
        // The interval is read on activation.
        _configurationProvider.GetFor(Arg.Any<string>()).Returns(new Configuration.Observers { WriteCoalescingInterval = writeCoalescingInterval });
        await Crash(keepReminders: true);
        await _observer.PartitionFailed(Partition, 42UL, ["Failed"], "stack");
        await _observer.RunWatchdogAsync();
        var canonical = Observer.PartitionReminderName(_failedPartitionsStorage.State.Partitions.Single().Id);

        // The retry that is about to report consumed its reminder when it started.
        await RemoveReminder(canonical);
        await RemoveReminder(Observer.FailedPartitionWakeupReminderName);
        return (canonical, Observer.FailedPartitionWakeupReminderName);
    }

    async Task RemoveReminder(string name)
    {
        if (await _observer.GetReminder(name) is { } reminder)
        {
            await _observer.UnregisterReminder(reminder);
        }
    }

    void BreakWritesOf(string name, Exception? error = null) => _silo.ReminderRegistry.Mock.Setup(registry => registry.RegisterOrUpdateReminder(
        It.IsAny<GrainId>(), name, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>())).ThrowsAsync(error ?? _writeError);

    Task Report(Outcome outcome)
    {
        var now = DateTimeOffset.UtcNow;
        return outcome switch
        {
            Outcome.NotRecovered => _observer.FailedPartitionNotRecovered(Partition),
            Outcome.Deferred => _observer.PartitionDeferred(Partition, new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), new(42))),
            _ => _observer.PartitionFailed(Partition, 42UL, ["Failed again"], "stack")
        };
    }

    public enum Outcome
    {
        NotRecovered = 0,
        FailedAgain = 1,
        Deferred = 2
    }
}
