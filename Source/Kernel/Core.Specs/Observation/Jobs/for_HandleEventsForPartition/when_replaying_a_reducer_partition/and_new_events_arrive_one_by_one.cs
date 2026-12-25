// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_new_events_arrive_one_by_one : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _events = [1UL, 2UL, 3UL, 4UL];
        _eventsPerBatch = 1;
    }

    Task Because() => Perform();

    [Fact] void should_keep_the_stored_read_model_until_every_event_is_handled() => _storedCountsWhileReducing.ShouldContainOnly(WrongCount, WrongCount, WrongCount, WrongCount);
    [Fact] void should_count_every_event_once() => StoredCount.ShouldEqual(4L);
}
