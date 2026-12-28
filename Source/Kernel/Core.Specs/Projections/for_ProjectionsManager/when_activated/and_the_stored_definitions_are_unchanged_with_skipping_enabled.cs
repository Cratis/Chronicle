// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orleans.TestKit;
using StorageRoot = Cratis.Chronicle.Storage.IStorage;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_activated;

public class and_the_stored_definitions_are_unchanged_with_skipping_enabled : given.a_projections_manager_grain
{
    const int ProjectionCount = 5;

    StorageRoot _storage;
    ReadModelDefinition _readModel;
    readonly Dictionary<ProjectionId, Projection> _projections = [];
    readonly ConcurrentBag<ProjectionId> _completedDefinitions = [];

    protected override ChronicleOptions CreateOptions() => new() { Features = new Features { SkipUnchangedProjectionDefinitionWrites = true } };

    protected override IReadModelSinkProvenance CreateProvenance(StorageRoot storage)
    {
        _storage = storage;
        return new ReadModelSinkProvenance(storage);
    }

    async Task Establish()
    {
        _readModel = CreateReadModelDefinition("the-read-model");
        _readModelDefinitions = [_readModel];
        _eventStoreStorage.ReadModels.FindOrDefault(_readModel.Identifier).Returns(_readModel);
        _state.Projections = Enumerable.Range(0, ProjectionCount).Select(i => CreateDefinition($"projection-{i}", _readModel.Identifier)).ToArray();

        var provider = new ProjectionDefinitionStorageProvider(_storage, _clock, _provenance, Options.Create(CreateOptions()));
        foreach (var definition in _state.Projections)
        {
            var key = new ProjectionKey(definition.Identifier, EventStore).ToString();
            var stored = definition with { };
            _eventStoreStorage.Projections.Has(definition.Identifier).Returns(true);
            _eventStoreStorage.Projections.Get(definition.Identifier).Returns(stored);
            _eventStoreStorage.Projections.FindOrDefault(definition.Identifier).Returns(stored);
            var grainStorage = new provider_backed_storage<ProjectionDefinition>(provider, GrainId.Create("projection", key));
            await grainStorage.ReadStateAsync();
            var silo = CreateProjectionSilo();
            silo.Options.StorageFactory = _ => grainStorage;
            _projections.Add(definition.Identifier, await silo.CreateGrainAsync<Projection>(key));
        }

        // Run the real projection grain and its storage provider when the manager forwards a definition.
        _projectionGrain.SetDefinition(Arg.Any<ProjectionDefinition>()).Returns(async call =>
        {
            var definition = call.Arg<ProjectionDefinition>();
            await _projections[definition.Identifier].SetDefinition(definition);
            _completedDefinitions.Add(definition.Identifier);
        });
    }

    async Task Because() => await _silo.TimerRegistry.FireAllAsync().WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

    [Fact] async Task should_check_each_projection_against_storage()
    {
        foreach (var definition in _state.Projections)
        {
            await _eventStoreStorage.Projections.Received(1).FindOrDefault(definition.Identifier);
        }
    }

    [Fact] void should_finish_setting_all_projection_definitions()
    {
        foreach (var definition in _state.Projections)
        {
            _completedDefinitions.Count(id => id == definition.Identifier).ShouldEqual(1);
        }
    }

    [Fact] Task should_perform_zero_provenance_inventories() => _storage.DidNotReceive().GetEventStores();
    [Fact] Task should_perform_zero_projection_definition_replaces() => _eventStoreStorage.Projections.DidNotReceive().Save(Arg.Any<ProjectionDefinition>());
    [Fact] Task should_perform_zero_read_model_definition_replaces() => _eventStoreStorage.ReadModels.DidNotReceive().Save(Arg.Any<ReadModelDefinition>());

    TestKitSilo CreateProjectionSilo()
    {
        var silo = new TestKitSilo();
        var comparer = new ObjectComparer();
        silo.AddService<IObjectComparer>(comparer);
        silo.AddService<IProjectionDefinitionComparer>(new ProjectionDefinitionComparer(_storage, comparer, NullLogger<ProjectionDefinitionComparer>.Instance));
        silo.AddService(_projectionFactory);
        silo.AddService(_storage);
        silo.AddService(Options.Create(CreateOptions()));
        return silo;
    }
}
