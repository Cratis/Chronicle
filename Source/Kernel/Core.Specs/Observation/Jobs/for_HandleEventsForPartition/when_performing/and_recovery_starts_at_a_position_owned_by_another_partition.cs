// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_recovery_starts_at_a_position_owned_by_another_partition : given.a_performing_job_step
{
    IEventSequenceStorage _sequence = null!;
    EventSequenceNumber _applied = EventSequenceNumber.Unavailable;

    void Establish()
    {
        _performState.StartEventSequenceNumber = 6UL;
        _performState.EventObservationState = EventObservationState.None;
        _sequence = _storage.GetEventStore(_performState.ObserverKey.EventStore)
            .GetNamespace(_performState.ObserverKey.Namespace).GetEventSequence(_performState.ObserverKey.EventSequenceId);
        _eventCursor.Current.Returns([AppendedEvent.EmptyWithEventSequenceNumber(7UL)]);
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                _applied = call.Arg<IEnumerable<AppendedEvent>>().Single().Context.SequenceNumber;
                return ObserverSubscriberResult.Ok(_applied);
            });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_apply_the_first_matching_event() => _applied.ShouldEqual((EventSequenceNumber)7UL);

    [Fact]
    async Task should_read_only_the_partition_from_the_recorded_lower_bound() => await _sequence.Received(1).GetRange(
        (EventSequenceNumber)6UL,
        EventSequenceNumber.Max,
        (EventSourceId)"some-partition",
        Arg.Any<IEnumerable<EventType>>(),
        Arg.Any<IEnumerable<Tag>?>(),
        Arg.Any<CancellationToken>());
}
