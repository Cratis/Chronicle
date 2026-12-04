// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_retrying_application_subscription;

public class and_state_entry_persistence_failed : given.an_application_observer_whose_resubscription_entry_failed_to_persist
{
    static readonly Key _healthyPartition = "healthy-partition";
    Exception? _retryError;
    Type? _stateAfterRetry;
    bool _onQueueAfterRetry;
    bool _establishedAfterRetry;
    EventSequenceNumber _nextAfterRetry = EventSequenceNumber.Unavailable;

    async Task Because()
    {
        _retryError = await Catch.Exception(Subscribe);
        _stateAfterRetry = (await _observer.GetCurrentState()).GetType();
        _onQueueAfterRetry = _onQueue;
        _establishedAfterRetry = await _observer.IsSubscriptionEstablished();
        _nextAfterRetry = (await _observer.GetState()).NextEventSequenceNumber;
        if (_onQueue)
        {
            await _observer.Handle(_healthyPartition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_eventType, _nextSequenceNumber)]);
        }
    }

    [Fact] void should_have_failed_the_resubscription() => _resubscriptionError.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_have_been_stranded_entering_in_flight_catch_up() => _stateAfterFailedResubscription.ShouldEqual(typeof(CatchingUpInFlight));
    [Fact] void should_have_kept_active_in_storage_after_the_failure() => _persistedAfterFailedResubscription.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_have_been_off_the_queue_after_the_failure() => _onQueueAfterFailedResubscription.ShouldBeFalse();
    [Fact] void should_accept_the_retry() => _retryError.ShouldBeNull();
    [Fact] void should_be_observing_after_the_retry() => _stateAfterRetry.ShouldEqual(typeof(Observing));
    [Fact] void should_be_back_on_the_queue_after_the_retry() => _onQueueAfterRetry.ShouldBeTrue();
    [Fact] void should_report_the_subscription_as_established() => _establishedAfterRetry.ShouldBeTrue();
    [Fact] async Task should_subscribe_to_the_queue_once() => await _appendedEventsQueues.Received(1).Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>());
    [Fact] void should_preserve_the_next_sequence_number() => _nextAfterRetry.ShouldEqual(_nextSequenceNumber);
    [Fact] async Task should_deliver_the_next_event_of_a_healthy_partition() => await _subscriber.Received(1).OnNext(_healthyPartition, Arg.Is<IEnumerable<AppendedEvent>>(events => events.Single().Context.SequenceNumber == _nextSequenceNumber), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_retain_the_failed_partition() => _failedPartitionsStorage.State.Partitions.ShouldContainOnly(_quarantinedPartition);
    [Fact] void should_keep_the_partition_quarantined() => _quarantinedPartition.IsQuarantined.ShouldBeTrue();
    [Fact] async Task should_not_retry_the_quarantined_partition() => await _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
    [Fact] async Task should_not_start_a_catch_up_job() => await _jobsManager.DidNotReceive().Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
    [Fact] async Task should_not_start_a_replay_job() => await _jobsManager.DidNotReceive().Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
}
