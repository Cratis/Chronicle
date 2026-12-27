// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_events_precede_the_read_model;

public class and_an_added_event_type_is_replayed : given.a_read_model_that_missed_an_event
{
    void Establish()
    {
        // The step reads the added type only. Event 15 is of the type the reducer already had.
        var existing = new EventTypeWithKeyExpression(new("existing-event", EventTypeGeneration.First), "$eventSourceId");
        _reducer = _reducer with { EventTypes = [existing, .. _reducer.EventTypes] };
        _performState.EventObservationState = EventObservationState.Replay;
        _performState.ReplayEpoch = new(Guid.NewGuid());
        _performState.RebuildsReadModel = true;
        _events = [10UL];
    }

    Task Because() => Perform();

    [Fact] void should_not_lose_the_event_of_the_added_type() => (StoredCount == 2L || PartitionStillHasWorkLeft).ShouldBeTrue();
}
