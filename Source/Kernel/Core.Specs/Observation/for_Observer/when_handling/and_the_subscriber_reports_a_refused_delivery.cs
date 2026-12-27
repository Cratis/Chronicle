// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_the_subscriber_reports_a_refused_delivery : given.an_observer_with_a_live_delivery_batch
{
    void Establish() => _subscriber.OnNext(Partition, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
        .Returns(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "refused") with
        {
            FailedPartition = Partition,
            FailedAt = FirstEvent,
            IsRefusalOnly = true
        });

    Task Because() => _observer.Handle(Partition, [_events[0]]);

    [Fact] void should_record_a_failure_without_spending_the_budget() => _failedPartitionsState.Partitions.Single().AttemptsInCurrentBudget.ShouldEqual(0);
    [Fact] void should_not_quarantine_the_partition() => _failedPartitionsState.Partitions.Single().IsQuarantined.ShouldBeFalse();
    [Fact] void should_schedule_a_retry() => _silo.ReminderRegistry.Mock.Verify(
        reminder => reminder.RegisterOrUpdateReminder(It.IsAny<GrainId>(), Observer.PartitionReminderName(_failedPartitionsState.Partitions.Single().Id), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()),
        Times.Once);
}
