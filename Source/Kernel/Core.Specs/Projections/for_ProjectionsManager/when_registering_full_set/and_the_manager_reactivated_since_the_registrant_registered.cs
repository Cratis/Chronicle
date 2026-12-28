// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.InMemory.Projections;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_full_set;

/// <summary>
/// The recorded registrants are stored with the definitions, so after the manager reactivates a registrant's full set
/// still retires a projection that registrant dropped, while another registrant's projection stays.
/// </summary>
public class and_the_manager_reactivated_since_the_registrant_registered : given.a_projections_manager_with_claim_based_retirement
{
    ProjectionDefinition _kept;
    ProjectionDefinition _dropped;
    ProjectionDefinition _other;
    ProjectionsManager _reactivated;

    async Task Establish()
    {
        var definitions = new ProjectionDefinitionsStorage();
        _eventStoreStorage.Projections.Returns(definitions);
        _kept = CreateDefinition("kept-projection", "kept-read-model");
        _dropped = CreateDefinition("dropped-projection", "dropped-read-model");
        _other = CreateDefinition("other-projection", "other-read-model");
        await definitions.Save(_kept);
        await definitions.Save(_dropped);
        await definitions.Save(_other);
        _state.Projections = [_kept, _dropped, _other];
        _readModelDefinitions =
        [
            CreateReadModelDefinition("kept-read-model", "keptContainer"),
            CreateReadModelDefinition("dropped-read-model", "droppedContainer"),
            CreateReadModelDefinition("other-read-model", "otherContainer")
        ];

        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
    }

    async Task Because()
    {
        await _grain.Register([_kept, _dropped], ProjectionOwner.Client, "app-a");
        await _grain.Register([_other], ProjectionOwner.Client, "app-b");
        _grain.Dispose();

        var provider = new ProjectionsManagerStorageProvider(_rootStorage, Microsoft.Extensions.Options.Options.Create(CreateOptions()!));
        var reloaded = new provider_backed_storage<ProjectionsManagerState>(provider, GrainId.Create("projections-manager", EventStore))
        {
            State = new()
        };
        await reloaded.ReadStateAsync();
        _reactivated = await ActivateManager(new TestKitSilo(), reloaded);
        await _reactivated.Register([_kept], ProjectionOwner.Client, "app-a");
    }

    [Fact] void should_unregister_the_dropped_projection_from_the_engine() => _projectionsServiceClient.Received(1).Unregister((EventStoreName)EventStore, (ProjectionId)"dropped-projection");
    [Fact] void should_not_unregister_the_other_registrants_projection() => _projectionsServiceClient.DidNotReceive().Unregister((EventStoreName)EventStore, (ProjectionId)"other-projection");
    [Fact] void should_not_unregister_the_kept_projection() => _projectionsServiceClient.DidNotReceive().Unregister((EventStoreName)EventStore, (ProjectionId)"kept-projection");
    [Fact] async Task should_keep_the_projections_of_both_registrants() =>
        (await _reactivated.GetProjectionDefinitions()).Select(definition => definition.Identifier.Value).ShouldContainOnly("kept-projection", "other-projection");

    void Destroy() => _reactivated?.Dispose();
}
