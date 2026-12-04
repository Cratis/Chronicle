// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_writing_a_nested_definition_equal_to_the_stored_one : given.a_skipping_provider
{
    void Establish()
    {
        var eventType = new EventType("added", 1);
        _state.State.Returns(Mapping(_firstDefinition, eventType, "count", "$event.count"));
        StoredIs(Mapping(_firstDefinition, eventType, "count", "$event.count"));
    }

    async Task Because() => await Write();

    [Fact] Task should_not_save() => _eventStoreStorage.Projections.DidNotReceive().Save(Arg.Any<ProjectionDefinition>());
}
