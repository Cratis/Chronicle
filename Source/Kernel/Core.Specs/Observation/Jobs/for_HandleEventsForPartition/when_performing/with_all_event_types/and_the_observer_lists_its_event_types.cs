// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.with_all_event_types;

public class and_the_observer_lists_its_event_types : given.a_wildcard_replay
{
    async Task Establish()
    {
        var subscription = await _observer.GetSubscription();
        _observer.GetSubscription().Returns(subscription with { EventTypes = EventTypeSet.From([_knownType]) });
    }

    Task Because() => PerformStep();

    [Fact] async Task should_not_check_for_new_event_types() => await _eventTypesStorage.DidNotReceive().GetLatestForAllEventTypes();
}
