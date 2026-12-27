// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_an_event_arrives_after_the_end_it_reads_through : given.a_reducer_partition_with_a_wrong_read_model
{
    EventSequenceNumber? HandledTo => _result.TryGetResult(out var stepResult) ? HandleEventsStepResults.ReadProgress(stepResult, new())?.LastHandledEventSequenceNumber : null;

    void Establish()
    {
        // A whole-observer replay counts from nothing, in a container of its own.
        _sink.RemoveAnyExisting(Partition);
        _events = [1UL, 2UL, 3UL];
        _performState.RebuildsReadModel = false;
        _performState.ReadsThrough = 2UL;
    }

    Task Because() => Perform();

    [Fact] void should_count_only_the_events_through_the_end() => StoredCount.ShouldEqual(2L);
    [Fact] void should_report_the_end_as_handled() => HandledTo.ShouldEqual(new EventSequenceNumber(2));
}
