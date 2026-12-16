// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_EventTypesStorage.when_resolving_schema_for_a_generation;

public class and_the_event_type_is_unregistered : given.an_event_types_storage
{
    Exception _exception;

    async Task Because() => _exception = await Catch.Exception(() => _storage.GetFor(new EventTypeId("never-registered"), EventTypeGeneration.First));

    [Fact] void should_report_the_event_type_unknown() => _exception.ShouldBeOfExactType<UnknownEventType>();
}
