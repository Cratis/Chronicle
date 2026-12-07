// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_with_version;

public class and_the_version_changes_and_one_definition_really_changed : given.a_projections_manager_grain
{
    ProjectionDefinition _same;
    ProjectionDefinition _different;

    void Establish()
    {
        _same = CreateDefinition("the-same-projection", "the-read-model");
        _different = CreateDefinition("the-different-projection", "the-read-model");
        _state.Projections = [_same with { Version = "1.0.0" }, _different with { Version = "1.0.0" }];
        _readModelDefinitions = [CreateReadModelDefinition("the-read-model")];
        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(call => call.ArgAt<ProjectionDefinition>(2).Identifier == _different.Identifier ? ProjectionDefinitionCompareResult.Different : ProjectionDefinitionCompareResult.Same);
    }

    async Task Because() => await _grain.Register([_same, _different], version: "1.1.0");

    [Fact] void should_record_the_new_version_on_both() => _state.Projections.ShouldEachConformTo(definition => definition.Version == "1.1.0");
    [Fact] async Task should_register_only_the_changed_definition_with_the_engine() => await _projectionsServiceClient.Received(1).Register(Arg.Any<EventStoreName>(), Arg.Is<IEnumerable<ProjectionDefinition>>(definitions => definitions.Select(definition => definition.Identifier.Value).SequenceEqual(new[] { "the-different-projection" })));
    [Fact] async Task should_set_the_unchanged_definition_on_its_grain_once() => await _projectionGrain.Received(1).SetDefinition(Arg.Is<ProjectionDefinition>(definition => definition.Identifier == _same.Identifier && definition.Version == "1.1.0"));
}
