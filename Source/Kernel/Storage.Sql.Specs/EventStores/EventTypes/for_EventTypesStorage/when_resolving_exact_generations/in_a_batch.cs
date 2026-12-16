// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventTypes;
using KernelEventType = Cratis.Chronicle.Concepts.Events.EventType;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_EventTypesStorage.when_resolving_exact_generations;

public class in_a_batch : given.an_event_types_storage
{
    IEnumerable<EventTypeSchema> _result;

    async Task Because() => _result = await _storage.GetFor([new KernelEventType(_eventTypeId, 3), new KernelEventType(_eventTypeId, _secondGeneration)]);

    [Fact] void should_only_return_the_stored_generation() => _result.Select(_ => _.Type.Generation).ShouldEqual(new[] { _secondGeneration });
}
