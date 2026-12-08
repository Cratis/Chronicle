// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventTypes.for_EventTypeRegistry.given;

namespace Cratis.Chronicle.Storage.EventTypes.for_EventTypeRegistry.when_registering_a_batch;

public class with_only_a_different_owner : a_registry
{
    Task Establish() => _registry.GetLatestForAllEventTypes();

    Task Because() => _registry.Register(
    [new(new(_eventTypeId, EventTypeOwner.Server, false, [new(2, PlainEventTypesStorage.SchemaFor("second"))], []), EventTypeSource.Code)]);

    [Fact] void should_forward_the_registration() => _storage.LastBatchIds.ShouldContainOnly(_eventTypeId);
}
