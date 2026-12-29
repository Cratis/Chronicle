// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_while_a_page_is_settled;

public class and_recording_a_partition_failure_throws : given.a_page_that_is_being_settled
{
    bool _recordingFailed;

    protected override ObserverState PersistedObserverState => _writes.PersistedState;

    void Establish()
    {
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [partition] = ObserverSubscriberResult.Ok(12UL),
                [other_partition] = ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "The event could not be handled")
            }));
        _writes.BeforeWrite = () =>
        {
            if (_writes.State.FailedPartitionCount != 1) return Task.CompletedTask;
            _recordingFailed = true;
            _writes.BeforeWrite = () => Task.CompletedTask;
            return Task.FromException(new IOException("The failure could not be recorded"));
        };
    }

    async Task Because()
    {
        var first = Append(10, partition);
        var failing = Append(11, other_partition);
        var last = Append(12, partition);
        await _observer.HandlePage([new(partition, [first, last]), new(other_partition, [failing])]);

        if (!_recordingFailed) throw new InvalidOperationException("The failure-recording write was not interrupted");

        // The failed-partition state in TestKit contains the attempted change in memory, not a durable failure.
        _failedPartitionsStorage.State = new FailedPartitions();
        await Crash();
        _jobsManager.ClearReceivedCalls();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<CatchingUpInFlight>();
        await RunStartedCatchUps();
    }

    [Fact] void should_deliver_the_event_whose_failure_could_not_be_recorded() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(11));
}
