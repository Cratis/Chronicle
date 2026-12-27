// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_other_partition_is_also_failed : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    async Task Establish()
    {
        await _observer.PartitionFailed(other_partition, _undelivered, ["failed"], string.Empty, FailureKind.Handling);
        _events.Append(44, partition.Value.ToString()!);
    }

    async Task Because() => await Retry();

    [Fact] void should_stop_next_at_the_other_failed_partition() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_undelivered);
}
