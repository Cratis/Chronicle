// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_property_mappings_are_reordered : given.a_skipping_provider
{
    static ProjectionDefinition WithMappings(ProjectionDefinition definition, params string[] paths) =>
        definition with
        {
            From = new Dictionary<EventType, FromDefinition>
            {
                [new EventType("added", 1)] = new(paths.ToDictionary(_ => new PropertyPath(_), _ => "$event." + _), "$eventSourceId", null)
            }
        };

    async Task Because()
    {
        var incoming = WithMappings(_firstDefinition, "parent", "parent.child");
        _state.State.Returns(incoming);
        StoredIs(WithMappings(_firstDefinition, "parent.child", "parent"));
        await Write();
    }

    [Fact] Task should_save_instead_of_skipping() => _eventStoreStorage.Projections.Received(1).Save(Arg.Any<ProjectionDefinition>());
}
