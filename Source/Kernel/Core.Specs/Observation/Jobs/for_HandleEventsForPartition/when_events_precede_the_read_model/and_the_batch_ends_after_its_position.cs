// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_events_precede_the_read_model;

public class and_the_batch_ends_after_its_position : given.a_read_model_that_missed_an_event
{
    void Establish()
    {
        _performState.StartEventSequenceNumber = 12UL;
        _events = [12UL, 15UL, 16UL];
    }

    Task Because() => Perform();

    [Fact] void should_not_lose_an_event() => (StoredCount >= 3L || PartitionStillHasWorkLeft).ShouldBeTrue();

    [Fact] void should_not_count_an_event_twice() => (StoredCount <= 3L).ShouldBeTrue();
}
