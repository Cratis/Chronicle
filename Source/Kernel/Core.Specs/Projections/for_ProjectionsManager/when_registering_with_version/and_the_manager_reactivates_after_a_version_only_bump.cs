// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.InMemory.Projections;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_with_version;

public class and_the_manager_reactivates_after_a_version_only_bump : given.a_projections_manager_grain
{
    ProjectionDefinition _definition;
    ProjectionsManager _reactivated;

    async Task Establish()
    {
        var definitions = new ProjectionDefinitionsStorage();
        _eventStoreStorage.Projections.Returns(definitions);
        _definition = CreateDefinition("projection", "model") with { Version = "1.0.0" };
        await definitions.Save(_definition);
        _state.Projections = [_definition];
        _readModelDefinitions = [CreateReadModelDefinition("model")];
        _definitionComparer.Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(call => call.ArgAt<ProjectionDefinition>(2).IsRewindable
                ? ProjectionDefinitionCompareResult.Same
                : ProjectionDefinitionCompareResult.Different);
    }

    async Task Because()
    {
        await _grain.Register([_definition], version: "1.1.0");
        _grain.Dispose();

        var provider = new ProjectionsManagerStorageProvider(_rootStorage, Microsoft.Extensions.Options.Options.Create(new Configuration.ChronicleOptions()));
        var reloaded = new provider_backed_storage<ProjectionsManagerState>(provider, GrainId.Create("projections-manager", EventStore))
        {
            State = new()
        };
        await reloaded.ReadStateAsync();
        _reactivated = await ActivateManager(new TestKitSilo(), reloaded);
        await _reactivated.Register([_definition with { IsRewindable = false }], version: "1.0.0");
    }

    [Fact] async Task should_keep_the_new_version_and_reject_the_older_definition() =>
        (await _reactivated.GetProjectionDefinitions()).Single().ShouldEqual(_definition with { Version = "1.1.0" });

    void Destroy() => _reactivated?.Dispose();
}
