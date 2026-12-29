// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_live_delivery_precedes_the_retry_start : an_observer_with_its_jobs
{
    async Task Establish()
    {
        _events.Append(43, other_partition.Value.ToString()!);
        _events.Append(44, partition.Value.ToString()!);
        _events.Append(45, partition.Value.ToString()!);
        await PartitionHasFailedAt(45);
        ObserverHasMovedTo(43);
        await _observer.RegisterCatchingUpPartitions([other_partition]);
        await _observer.Handle(other_partition, [_events.At(43UL)]);
        await Retry();
    }

    async Task Because()
    {
        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(43));
        await _observer.Handle(partition, [_events.At(44UL)]);
    }

    [Fact] void should_have_retried_from_the_failure() => _retryStarts.ShouldContain(new EventSequenceNumber(45));
    [Fact] void should_deliver_the_event_the_retry_never_read() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(44));
}
