// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Keys;
using Cratis.Monads;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer_with_a_failed_partition_and_a_queue_subscription : an_observer_that_runs_its_catch_ups
{
    protected static readonly EventSequenceNumber failed_at = 0UL;
    protected static readonly EventSequenceNumber next_healthy_event = 6UL;

    protected bool _queueHoldsSubscription = true;
    protected virtual EventSequenceNumber MissedHealthyEvent => 1UL;
    protected FailedPartition Failure => _failedPartitionsStorage.State.Partitions.Single(_ => _.Partition == partition);

    async Task Establish()
    {
        var index = Substitute.For<IObserverKeyIndex>();
        index.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(call => new ObserverKeysForTesting(
            [.. _events.Between(call.Arg<EventSequenceNumber>(), EventSequenceNumber.Max, null).Select(_ => (Key)_.Context.EventSourceId.Value).Distinct()]));
        var indexes = Substitute.For<IObserverKeyIndexes>();
        indexes.GetFor(Arg.Any<ObserverKey>(), Arg.Any<ObserverReaderScope>()).Returns(index);
        _eventStoreNamespaceStorage.ObserverKeyIndexes.Returns(indexes);

        _appendedEventsQueues.IsSubscribed(_observerKey).Returns(_ => _queueHoldsSubscription);
        _appendedEventsQueues.Configure().Subscribe(_observerKey, Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>()).Returns(_ =>
        {
            _queueHoldsSubscription = true;
            return new AppendedEventsQueueSubscription(_observerKey, 0);
        });
        await Resubscribe();

        // Drain the recovery sweep from subscribing before introducing a failure that is still waiting for its reminder.
        await LetTheObserverSettle();
        _appendedEventsQueues.ClearReceivedCalls();
        _jobsManager.ClearReceivedCalls();

        _events.Append(failed_at.Value, partition.ToString());
        await PartitionHasFailedAt(failed_at.Value);
        _events.Append(2, partition.ToString());
        _events.Append(3, partition.ToString());
        _events.Append(MissedHealthyEvent.Value, other_partition.ToString());
    }

    protected void ListRetryAsRunningWhenStarted()
    {
        var job = JobId.New();
        _jobsManager.Configure().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>()).Returns(call =>
        {
            HasOutstandingJobs(new JobState { Id = job, Status = JobStatus.Running, Request = call.Arg<RetryFailedPartitionRequest>() });
            return Result<JobId, StartJobError>.Success(job);
        });
    }

    protected async Task RecoverAndDeliver(Func<Task> recover)
    {
        _queueHoldsSubscription = false;
        await recover();
        await LetTheObserverSettle();
        if (!_queueHoldsSubscription) return;

        var failed = _events.Append(5, partition.ToString());
        var healthy = _events.Append(next_healthy_event.Value, other_partition.ToString());
        await _observer.Handle(partition, [failed]);
        await _observer.Handle(other_partition, [healthy]);
    }

    protected void ShouldHaveDeliveredOnlyHealthyEvents() =>
        _receivedByHealthyClient.SequenceEqual([MissedHealthyEvent, next_healthy_event]).ShouldBeTrue();

    protected void ShouldHaveStartedOnlyTheOriginalRetry()
    {
        var retry = StartedRequests<RetryFailedPartitionRequest>().Single();
        retry.Key.ShouldEqual(partition);
        retry.FromSequenceNumber.ShouldEqual(failed_at);
    }

    protected void ShouldNotHaveReplacedTheQueueSubscription() =>
        _appendedEventsQueues.DidNotReceive().Subscribe(_observerKey, Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>());

    protected void ShouldNotHaveStartedARetry() => StartedRequests<RetryFailedPartitionRequest>().ShouldBeEmpty();
}
