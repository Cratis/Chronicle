// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.InMemory.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_with_version;

public class and_the_stored_version_changed_concurrently : given.a_projections_manager_grain
{
    ProjectionDefinition _incoming;
    ProjectionDefinition _concurrent;
    Exception _failure;

    async Task Establish()
    {
        var definitions = new ProjectionDefinitionsStorage();
        _eventStoreStorage.Projections.Returns(definitions);
        _incoming = CreateDefinition("projection", "model") with { Version = "1.0.0" };
        _state.Projections = [_incoming];
        _concurrent = _incoming with { Version = "1.2.0" };
        await definitions.Save(_concurrent);
        _definitionComparer.Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
    }

    async Task Because() => _failure = await Catch.Exception(() => _grain.Register([_incoming], version: "1.1.0"));

    [Fact] async Task should_report_the_conflict_and_expose_the_stored_version()
    {
        _failure.ShouldBeOfExactType<SomeProjectionDefinitionsFailedToRegister>();
        ((SomeProjectionDefinitionsFailedToRegister)_failure).Failures[_incoming.Identifier].ShouldBeOfExactType<ProjectionVersionChangedConcurrently>();
        (await _grain.GetProjectionDefinitions()).Single().ShouldEqual(_concurrent);
    }
}
