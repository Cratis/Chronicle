// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_only_the_last_delivery_reaches_an_older_silo : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _events = [1UL, 2UL, 3UL];
        _eventsPerBatch = 1;
        _reachesOlderSilo = delivery => delivery == 4;
    }

    Task Because() => Perform();

    [Fact] Task should_record_the_failure_at_the_start_of_the_range() => ReportedFailureAtTheStart();
}
