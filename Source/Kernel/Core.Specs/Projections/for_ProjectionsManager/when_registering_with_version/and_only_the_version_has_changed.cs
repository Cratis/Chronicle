// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.InMemory.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_with_version;

public class and_only_the_version_has_changed : given.a_projections_manager_grain
{
    async Task Establish()
    {
        var definitions = new ProjectionDefinitionsStorage();
        _eventStoreStorage.Projections.Returns(definitions);
        var definition = CreateDefinition("the-projection", "the-read-model") with { Version = "1.0.0" };
        await definitions.Save(definition);
        _state.Projections = [definition];
        _readModelDefinitions = [CreateReadModelDefinition("the-read-model")];
        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
    }

    async Task Because() => await _grain.Register([CreateDefinition("the-projection", "the-read-model")], version: "1.1.0");

    [Fact] async Task should_record_the_new_version_in_registered_and_stored_definitions()
    {
        (await _grain.GetProjectionDefinitions()).Single().Version.ShouldEqual("1.1.0");
        (await _grain.GetStoredProjectionDefinition("the-projection"))!.Version.ShouldEqual("1.1.0");
    }
    [Fact] async Task should_write_the_manager_state() => await _stateStorage.Received(1).WriteStateAsync();
    [Fact] void should_not_wake_the_projection_grain() => _projectionGrain.DidNotReceiveWithAnyArgs().SetDefinition(default!);
    [Fact] async Task should_not_register_anything_with_the_engine() => await _projectionsServiceClient.DidNotReceive().Register(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ProjectionDefinition>>());
    [Fact] async Task should_not_build_a_projection_for_any_namespace() => await _projectionFactory.DidNotReceive().Create(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ReadModelDefinition>());
}
