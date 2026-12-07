// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Contracts.Events;
using EventTypeMigrationDefinition = Cratis.Chronicle.Concepts.Events.EventTypeMigrationDefinition;
using MemoryStorage = Cratis.Chronicle.Storage.InMemory.Events.EventTypes.EventTypesStorage;

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar.when_registering;

public class and_many_event_types_change : given.all_dependencies
{
    // Every invalidation makes the next registry read reload all event types, so reading the changed definitions one at
    // a time reloaded the whole registry once per changed type - minutes for an application with thousands of them.
    const int Count = 50;
    MemoryStorage _memory;

    void Establish()
    {
        _memory = new();
        _eventTypesStorage.GetAllDefinitions().Returns(_ => _memory.GetAllDefinitions());
        _eventTypesStorage.Register(Arg.Any<IEnumerable<EventTypeToRegister>>()).Returns(call => _memory.Register(call.Arg<IEnumerable<EventTypeToRegister>>()));
        _eventTypesStorage.RecordMigrationsVersion(Arg.Any<EventTypeId>(), Arg.Any<EventTypeMigrationsVersion>(), Arg.Any<IEnumerable<EventTypeMigrationDefinition>>())
            .Returns(call => _memory.RecordMigrationsVersion(call.Arg<EventTypeId>(), call.Arg<EventTypeMigrationsVersion>(), call.Arg<IEnumerable<EventTypeMigrationDefinition>>()));
    }

    async Task Because() =>
        await _subject.Register(
            "test-store",
            Enumerable.Range(0, Count).Select(index => new EventTypeRegistration
            {
                Type = new() { Id = $"event-{index}", Generation = 1 },
                Schema = """{"type":"object","properties":{"value":{"type":"string"}}}"""
            }).ToArray(),
            false,
            _storage,
            _eventTypesCacheClient,
            _patternCapture);

    [Fact] void should_record_the_migrations_version_of_every_changed_type() =>
        _eventTypesStorage.Received(Count).RecordMigrationsVersion(Arg.Any<EventTypeId>(), Arg.Any<EventTypeMigrationsVersion>(), Arg.Any<IEnumerable<EventTypeMigrationDefinition>>());

    [Fact] void should_invalidate_every_changed_type() =>
        _eventTypesCacheClient.Received(Count).Invalidate(Arg.Any<EventStoreName>(), Arg.Any<EventTypeId>());

    [Fact] void should_not_read_the_definitions_one_at_a_time() =>
        _eventTypesStorage.DidNotReceive().GetDefinition(Arg.Any<EventTypeId>());

    [Fact] void should_read_all_definitions_once_before_and_once_after_registering() =>
        _eventTypesStorage.Received(2).GetAllDefinitions();

    void Destroy() => _memory.Dispose();
}
