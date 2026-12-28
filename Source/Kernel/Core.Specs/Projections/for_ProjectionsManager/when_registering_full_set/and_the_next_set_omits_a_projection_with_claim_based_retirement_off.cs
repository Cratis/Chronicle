// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_full_set;

public class and_the_next_set_omits_a_projection_with_claim_based_retirement_off : given.a_projections_manager_grain
{
    ProjectionDefinition _remaining;
    ProjectionDefinition _omitted;
    ProjectionDefinition _theirs;

    void Establish()
    {
        _remaining = CreateDefinition("remaining-projection", "remaining-read-model");
        _omitted = CreateDefinition("omitted-projection", "omitted-read-model");
        _theirs = CreateDefinition("their-projection", "their-read-model");
        _state.Projections = [_remaining, _omitted, _theirs];
        _readModelDefinitions =
        [
            CreateReadModelDefinition("remaining-read-model", "remainingContainer"),
            CreateReadModelDefinition("omitted-read-model", "omittedContainer"),
            CreateReadModelDefinition("their-read-model", "theirContainer")
        ];
        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
    }

    async Task Because()
    {
        await _grain.Register([_theirs], ProjectionOwner.Client, "their-app");
        await _grain.Register([_remaining, _omitted], ProjectionOwner.Client, "my-app");
        await _grain.Register([_remaining], ProjectionOwner.Client, "my-app");
    }

    [Fact] async Task should_retire_only_the_omitted_observer() => await _observerGrain.Received(1).Retire();
    [Fact] void should_keep_the_remaining_and_the_other_applications_projections() => _state.Projections.ShouldContainOnly(_remaining, _theirs);
    [Fact] async Task should_not_store_claims() =>
        await _eventStoreStorage.Projections.DidNotReceive().SetRegistrants(Arg.Any<IReadOnlyDictionary<ProjectionId, string>>());
}
