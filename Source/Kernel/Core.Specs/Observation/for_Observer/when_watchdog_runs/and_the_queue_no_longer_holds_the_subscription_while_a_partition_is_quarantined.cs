// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

/// <summary>
/// A quarantined partition is deliberately stopped and nothing drives it forward, so it cannot stand in for the
/// recovery of an observer that fell off its queue: every healthy partition would stay silent with it.
/// </summary>
public class and_the_queue_no_longer_holds_the_subscription_while_a_partition_is_quarantined : given.an_observer_behind_on_a_relevant_event
{
    readonly FailedPartition _quarantinedPartition = new() { Partition = (Key)"quarantined-partition", IsQuarantined = true };

    void Establish()
    {
        _failedPartitionsStorage.State.Partitions = [_quarantinedPartition];
        _appendedEventsQueues.IsSubscribed(_observerKey).Returns(false);
    }

    async Task Because() => await _observer.RunWatchdogAsync();

    [Fact] void should_resubscribe_the_observer_to_its_queue() => _appendedEventsQueues
        .Received(1)
        .Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>());

    [Fact] void should_retain_the_failed_partition() => _failedPartitionsStorage.State.Partitions.ShouldContainOnly(_quarantinedPartition);
    [Fact] void should_keep_the_partition_quarantined() => _quarantinedPartition.IsQuarantined.ShouldBeTrue();
    [Fact] void should_not_retry_the_quarantined_partition() => _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
}
