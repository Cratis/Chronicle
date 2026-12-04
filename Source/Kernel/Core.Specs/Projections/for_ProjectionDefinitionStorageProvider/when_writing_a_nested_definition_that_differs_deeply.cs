// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_writing_a_nested_definition_that_differs_deeply : given.a_skipping_provider
{
    [Theory]
    [InlineData("tombstone-only")]
    [InlineData("nested-mapping")]
    public async Task should_save_instead_of_skipping(string difference)
    {
        var eventType = new EventType("added", 1);
        var incoming = Mapping(_firstDefinition, eventType, "count", "$event.count");
        var stored = difference == "tombstone-only"
            ? Mapping(_firstDefinition, eventType with { Tombstone = true }, "count", "$event.count")
            : Mapping(_firstDefinition, eventType, "count", "$event.total");
        _state.State.Returns(incoming);
        StoredIs(stored);

        await Write();

        await _provenance.Received(1).Preserve(Arg.Any<Cratis.Chronicle.Concepts.EventStoreName>());
        await _eventStoreStorage.Projections.Received(1).Save(incoming);
    }
}
