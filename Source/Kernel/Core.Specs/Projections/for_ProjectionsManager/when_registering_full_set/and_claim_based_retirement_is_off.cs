// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.Projections;
using Microsoft.Extensions.Options;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_full_set;

public class and_claim_based_retirement_is_off : given.a_projections_manager_grain
{
    IProjectionDefinitionsStorage _definitions;
    ProjectionDefinition _kept;
    ProjectionDefinition _replacement;
    ProjectionsManager _reactivated;

    void Establish()
    {
        _kept = CreateDefinition("kept-projection", "kept-read-model");
        _replacement = CreateDefinition("reused-projection", "replacement-read-model");
        _definitions = Substitute.For<IProjectionDefinitionsStorage>();
        _definitions.GetAll().Returns([_kept, _replacement]);

        // An old silo reused the identifier without removing the former registrant's claim.
        _definitions.GetRegistrants().Returns(new Dictionary<ProjectionId, string> { [_replacement.Identifier] = "app-a" });
        _eventStoreStorage.Projections.Returns(_definitions);
        _readModelDefinitions = [CreateReadModelDefinition("kept-read-model"), CreateReadModelDefinition("replacement-read-model")];
        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
    }

    async Task Because()
    {
        _grain.Dispose();
        var provider = new ProjectionsManagerStorageProvider(_rootStorage, Options.Create(CreateOptions() ?? new ChronicleOptions()));
        var reloaded = new provider_backed_storage<ProjectionsManagerState>(provider, GrainId.Create("projections-manager", EventStore))
        {
            State = new()
        };
        await reloaded.ReadStateAsync();
        _reactivated = await ActivateManager(new TestKitSilo(), reloaded);
        await _reactivated.Register([_kept], ProjectionOwner.Client, "app-a");
    }

    [Fact] async Task should_keep_the_replacement_projection() =>
        (await _reactivated.GetProjectionDefinitions()).ShouldContainOnly(_kept, _replacement);

    [Fact] async Task should_not_read_stored_claims() => await _definitions.DidNotReceive().GetRegistrants();

    [Fact] async Task should_clear_stored_claims_on_activation() => await _definitions.Received(1).ClearRegistrants();

    [Fact] async Task should_not_write_claims() =>
        await _definitions.DidNotReceive().SetRegistrants(Arg.Any<IReadOnlyDictionary<ProjectionId, string>>());

    void Destroy() => _reactivated?.Dispose();
}
