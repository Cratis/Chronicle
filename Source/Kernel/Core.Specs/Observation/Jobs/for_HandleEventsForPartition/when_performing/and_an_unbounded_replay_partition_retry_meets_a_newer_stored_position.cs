// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_an_unbounded_replay_partition_retry_meets_a_newer_stored_position : given.a_failed_replay_partition_retry
{
    protected override EventSequenceNumber? ReplayUpTo => null;

    [Fact] Task should_deliver_without_a_retry_position() => ShouldDeliverWithoutARetryPosition();
    [Fact] Task should_deliver_the_event_as_live() => _projectionDelivery.Received(1).OnNext(
        _partition,
        Arg.Is<IEnumerable<AppendedEvent>>(events => events.All(_ => !_.Context.ObservationState.HasFlag(EventObservationState.Replay))),
        Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_handle_the_event() => _handledContexts.ShouldNotBeEmpty();
    [Fact] void should_handle_it_as_a_replay_retry() => ShouldHandleItAsAReplayRetry();
    [Fact] void should_not_refuse_the_retry() => ShouldNotReportTheRetryAsFailed();
}
