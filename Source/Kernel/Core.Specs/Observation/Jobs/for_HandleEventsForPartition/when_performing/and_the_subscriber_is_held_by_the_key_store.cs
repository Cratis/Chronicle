// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_the_subscriber_is_held_by_the_key_store : given.a_performing_job_step
{
    void Establish() =>
        _observerSubscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "held") with { Kind = FailureKind.ProtectedContentUnavailable });

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact]
    void should_report_the_partition_as_waiting_for_the_key_store_at_the_held_event() =>
        _observer.Received(1).PartitionFailed(
            (Key)"some-partition",
            first_event_sequence_number,
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<string>(),
            FailureKind.ProtectedContentUnavailable);
}
