// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_every_event_was_handled_by_an_earlier_run : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _events = [1UL, 2UL, 3UL];
        _eventsPerBatch = 1;
        _performState.LastSuccessfullyHandledEventSequenceNumber = 3UL;
    }

    Task Because() => Perform();

    [Fact] void should_count_every_event_once() => StoredCount.ShouldEqual(3L);
    [Fact] Task should_not_fail() => ReportedNoFailure();
}
