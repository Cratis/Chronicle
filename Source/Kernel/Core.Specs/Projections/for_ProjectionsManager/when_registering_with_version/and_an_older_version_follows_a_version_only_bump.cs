// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_with_version;

public class and_an_older_version_follows_a_version_only_bump : given.a_projections_manager_grain
{
    ProjectionDefinition _definition;

    void Establish()
    {
        _definition = CreateDefinition("the-projection", "the-read-model");
        _state.Projections = [_definition with { Version = "1.0.0" }];
        _readModelDefinitions = [CreateReadModelDefinition("the-read-model")];
        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
    }

    async Task Because()
    {
        await _grain.Register([_definition], version: "1.1.0");
        await _grain.Register([_definition], version: "1.0.0");
    }

    [Fact] void should_keep_the_newer_version() => _state.Projections.Single().Version.ShouldEqual("1.1.0");

    [Fact]
    async Task should_set_the_definition_on_the_grain_only_for_the_bump()
    {
        await _projectionGrain.Received(1).SetDefinition(Arg.Any<ProjectionDefinition>());
        await _projectionGrain.Received(1).SetDefinition(Arg.Is<ProjectionDefinition>(definition => definition.Version == "1.1.0"));
    }

    [Fact] async Task should_not_register_anything_with_the_engine() => await _projectionsServiceClient.DidNotReceive().Register(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ProjectionDefinition>>());
}
