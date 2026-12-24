// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_retrying_a_failed_reducer_replay;

public class from_the_start_of_the_range : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _performState.EventObservationState = EventObservationState.None;
        _performState.EpisodeId = FailedPartitionId.New();
        _performState.StartEventSequenceNumber = EventSequenceNumber.First;
    }

    Task Because() => Perform();

    [Fact] void should_replace_the_wrong_read_model() => StoredCount.ShouldEqual(2L);
}
