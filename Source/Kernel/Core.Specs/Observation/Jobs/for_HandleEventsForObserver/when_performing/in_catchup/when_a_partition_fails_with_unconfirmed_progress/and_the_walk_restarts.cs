// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.in_catchup.when_a_partition_fails_with_unconfirmed_progress;

public class and_the_walk_restarts : given.a_step_with_a_failed_delivery
{
    async Task Establish()
    {
        ArrangeFailedDelivery(ObserverSubscriberState.Failed);
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(
            Task.FromResult(Windows(Guid.Empty)),
            Task.FromException<IReadOnlyDictionary<SiloAddress, Guid[]>>(new ObserverFlushFailed()));
        await _jobStep.InvokePerformStep(_performState);

        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(Task.FromResult(Windows(Guid.Empty)));
        _eventCursor.MoveNext().Returns(true, false);
        _observerSubscriber.ClearReceivedCalls();
    }

    async Task Because() => await _jobStep.InvokePerformStep(_stateStorage.State);

    [Fact] void should_restart_at_the_first_event() => _startSequenceNumber.ShouldEqual(EventSequenceNumber.First);

    [Fact] async Task should_redeliver_the_uncheckpointed_event_of_the_failed_partition() =>
        await _observerSubscriber.Received(1).OnNext((Key)"module", Arg.Is<IEnumerable<AppendedEvent>>(events => events.Single().Context.SequenceNumber == (EventSequenceNumber)1UL), Arg.Any<ObserverSubscriberContext>());

    [Fact] async Task should_redeliver_the_uncheckpointed_event_of_the_other_partition() =>
        await _observerSubscriber.Received(1).OnNext((Key)"feature", Arg.Is<IEnumerable<AppendedEvent>>(events => events.Single().Context.SequenceNumber == (EventSequenceNumber)2UL), Arg.Any<ObserverSubscriberContext>());
}
