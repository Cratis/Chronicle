// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

public class and_delivery_is_refused_while_waiting_for_a_client : given.an_observer_with_subscription
{
    const string Partition = "partition";

    protected override Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, MaxRetryAttempts = 1 };

    async Task Establish()
    {
        var now = DateTimeOffset.UtcNow;
        await _observer.PartitionDeferred(Partition, new(Guid.NewGuid(), PartitionDeferralReason.WaitingForClient, now, now.AddMinutes(1), 42UL));

        _silo.ReminderRegistry.Mock.Invocations.Clear();
    }

    async Task Because()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var failure = _failedPartitionsState.Partitions.Single();
            await _observer.PartitionFailed(Partition, 42UL, ["refused"], string.Empty, FailureKind.Handling, failure.Id, failure.Deferral?.Id, new PartitionFailureContext { IsRefusalOnly = true });
        }
    }

    [Fact] void should_clear_the_client_wait() => _failedPartitionsState.Partitions.Single().Deferral.ShouldBeNull();
    [Fact] void should_not_spend_the_retry_budget() => _failedPartitionsState.Partitions.Single().AttemptsInCurrentBudget.ShouldEqual(0);
    [Fact] void should_not_quarantine_the_partition() => _failedPartitionsState.Partitions.Single().IsQuarantined.ShouldBeFalse();
    [Fact] void should_schedule_a_retry() => _silo.ReminderRegistry.Mock.Verify(
        reminder => reminder.RegisterOrUpdateReminder(It.IsAny<GrainId>(), Observer.PartitionReminderName(_failedPartitionsState.Partitions.Single().Id), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()),
        Times.AtLeastOnce);
}
