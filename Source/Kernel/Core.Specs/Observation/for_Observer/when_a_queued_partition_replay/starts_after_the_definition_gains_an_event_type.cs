// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class starts_after_the_definition_gains_an_event_type : a_partition_with_replay_requests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_use_current_event_types_only_for_an_all_types_request(bool allTypes)
    {
        var addedType = new EventType("89bc7e9c-478d-4df0-bfee-606498ab0a60", EventTypeGeneration.First);
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor, EventTypes = [event_type] };
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        if (allTypes) await _observer.ReplayPartition(_partition);
        else await _observer.ReplayPartition(_partition, EventTypeSet.From([event_type]));
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [event_type, addedType] };

        await Complete(0);

        _starts[1].Request.EventTypes.ShouldEqual(allTypes ? new[] { event_type, addedType } : new[] { event_type });
    }
}
