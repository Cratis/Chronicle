// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_full_set;

/// <summary>
/// A registrant whose claim on another registrant's projection could not be stored must not retire that projection
/// with its full set, since after a reactivation the stored registrant would still be the original one.
/// </summary>
public class and_the_registrants_claim_was_not_stored : given.a_projections_manager_with_claim_based_retirement
{
    ProjectionDefinition _shared;
    ProjectionDefinition _own;
    IProjectionDefinitionsStorage _definitions;

    async Task Establish()
    {
        _definitions = Substitute.For<IProjectionDefinitionsStorage>();
        _definitions.SetRegistrants(Arg.Any<IReadOnlyDictionary<ProjectionId, string>>())
            .Returns(Task.CompletedTask, Task.FromException(new InvalidOperationException("storage unavailable")), Task.CompletedTask);
        _eventStoreStorage.Projections.Returns(_definitions);
        _shared = CreateDefinition("shared-projection", "shared-read-model");
        _own = CreateDefinition("own-projection", "own-read-model");
        _state.Projections = [_shared, _own];
        _readModelDefinitions = [CreateReadModelDefinition("shared-read-model", "sharedContainer"), CreateReadModelDefinition("own-read-model", "ownContainer")];
        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);

        await _grain.Register([_shared], registrant: "app-a");
        await Catch.Exception(() => _grain.Register([_shared], registrant: "app-b"));
    }

    async Task Because() => await _grain.Register([_own], ProjectionOwner.Client, "app-b");

    [Fact] void should_not_unregister_the_projection_claimed_without_storing() => _projectionsServiceClient.DidNotReceive().Unregister((EventStoreName)EventStore, (ProjectionId)"shared-projection");
    [Fact] void should_keep_both_projections() => _state.Projections.ShouldContainOnly(_shared, _own);
}
