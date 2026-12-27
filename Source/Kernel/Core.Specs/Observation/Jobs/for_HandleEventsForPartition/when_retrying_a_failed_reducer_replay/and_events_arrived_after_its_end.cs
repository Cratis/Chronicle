// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_retrying_a_failed_reducer_replay;

/// <summary>
/// The replay read through event 2. Its retry has no such end, so it also reads the event appended after it.
/// </summary>
public class and_events_arrived_after_its_end : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _events = [1UL, 2UL, 3UL];
        _performState.EventObservationState = EventObservationState.None;
        _performState.RebuildsReadModel = false;
        _performState.StartEventSequenceNumber = EventSequenceNumber.First;
    }

    Task Because() => Perform();

    [Fact] void should_rebuild_the_read_model_from_every_event() => StoredCount.ShouldEqual(3L);
}
