// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventTypes.for_EventTypeRegistry.given;

namespace Cratis.Chronicle.Storage.EventTypes.for_EventTypeRegistry.when_registering_a_batch;

public class that_is_unchanged : a_registry
{
    IEnumerable<EventTypeId> _mutated;
    int _readsBeforeRegistration;

    async Task Establish()
    {
        await _storage.Register(new(_otherEventTypeId, 1), PlainEventTypesStorage.SchemaFor("other"), visibility: EventTypeVisibility.Public);
        await _registry.GetLatestForAllEventTypes();
        _readsBeforeRegistration = _storage.Reads;
    }

    async Task Because() => _mutated = await _registry.Register(
    [
        new(new(_eventTypeId, EventTypeOwner.Client, false, [new(2, PlainEventTypesStorage.SchemaFor("second"))], []), EventTypeSource.Code),
        new(new(_otherEventTypeId, EventTypeOwner.Client, false, [new(1, PlainEventTypesStorage.SchemaFor("other"))], []), EventTypeSource.Code)
    ]);

    [Fact] void should_report_no_mutations() => _mutated.ShouldBeEmpty();
    [Fact] void should_not_register_with_the_provider() => _storage.BatchRegistrations.ShouldEqual(0);
    [Fact] void should_not_read_from_the_provider() => _storage.Reads.ShouldEqual(_readsBeforeRegistration);
}
