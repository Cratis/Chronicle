// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_an_event_recorded_as_handled_was_never_delivered : given.a_reducer_partition_with_a_wrong_read_model
{
    long? _countBeforeTheReplay;

    async Task Establish()
    {
        _events = [1UL, 2UL, 3UL];

        // The read model counts events 1 and 2 only, while its handled position says that event 3 is included.
        var lackingTheLastEvent = new ExpandoObject();
        ((IDictionary<string, object?>)lackingTheLastEvent)["count"] = 2L;
        await _sink.ReplaceIsolated(Partition, lackingTheLastEvent, 3UL);
        _countBeforeTheReplay = StoredCount;
    }

    Task Because() => Perform();

    [Fact] void should_lack_the_event_before_the_replay() => _countBeforeTheReplay.ShouldEqual(2L);
    [Fact] void should_include_the_event_in_the_read_model() => StoredCount.ShouldEqual(3L);
}
