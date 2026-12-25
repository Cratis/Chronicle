// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_one_partition_is_held_by_the_key_store : given.a_partition_page_job_step
{
    void Establish() =>
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [(Key)"module"] = ObserverSubscriberResult.Ok(3UL),
                [(Key)"feature"] = ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "held") with { Kind = FailureKind.ProtectedContentUnavailable }
            }));

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact]
    void should_report_the_partition_as_waiting_for_the_key_store_at_the_held_event() =>
        _observer.Received(1).PartitionFailed(
            (Key)"feature",
            (EventSequenceNumber)2UL,
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<string>(),
            FailureKind.ProtectedContentUnavailable);
}
