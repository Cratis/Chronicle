// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering;

/// <summary>
/// A registrant that could not be stored is stored by the caller's retry, even though the manager already
/// recorded it in memory, so a later reactivation still knows who registered the projection.
/// </summary>
public class and_storing_the_registrant_fails_once : given.a_projections_manager_with_claim_based_retirement
{
    ProjectionDefinition _definition;
    IProjectionDefinitionsStorage _definitions;
    Exception _firstError;
    Exception _retryError;

    void Establish()
    {
        _definitions = Substitute.For<IProjectionDefinitionsStorage>();
        _definitions.SetRegistrants(Arg.Any<IReadOnlyDictionary<ProjectionId, string>>())
            .Returns(Task.FromException(new InvalidOperationException("storage unavailable")), Task.CompletedTask);
        _eventStoreStorage.Projections.Returns(_definitions);
        _definition = CreateDefinition("projection", "model");
        _state.Projections = [_definition];
        _readModelDefinitions = [CreateReadModelDefinition("model")];
        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
    }

    async Task Because()
    {
        _firstError = await Catch.Exception(() => _grain.Register([_definition], registrant: "my-app"));
        _retryError = await Catch.Exception(() => _grain.Register([_definition], registrant: "my-app"));
    }

    [Fact] void should_report_the_failed_write_to_the_first_caller() => _firstError.ShouldBeOfExactType<SomeProjectionDefinitionsFailedToRegister>();
    [Fact] void should_succeed_on_retry() => _retryError.ShouldBeNull();
    [Fact] async Task should_write_the_registrant_again_on_retry() =>
        await _definitions.Received(2).SetRegistrants(Arg.Is<IReadOnlyDictionary<ProjectionId, string>>(registrants => registrants[(ProjectionId)"projection"] == "my-app"));
}
