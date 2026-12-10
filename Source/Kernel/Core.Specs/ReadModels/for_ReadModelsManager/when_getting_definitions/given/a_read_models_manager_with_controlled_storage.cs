// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Storage.Sinks;
using Orleans.Core;
using Orleans.TestKit;
using KernelStorage = Cratis.Chronicle.Storage.IStorage;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_getting_definitions.given;

public class a_read_models_manager_with_controlled_storage : Specification
{
    protected readonly TestKitSilo _silo = new();
    protected IStorage<ReadModelsManagerState> _storage;
    protected ReadModelsManager _manager;
    protected ReadModelDefinition _stored;

    protected virtual IEnumerable<ReadModelDefinition> StoredDefinitions => [_stored];

    async Task Establish()
    {
        _stored = for_ReadModelsManager.given.a_read_models_manager.DefinitionFor("stored", "Stored");
        _storage = Substitute.For<IStorage<ReadModelsManagerState>>();
        _storage.State = new ReadModelsManagerState { ReadModels = StoredDefinitions };
        _storage.WriteStateAsync().Returns(Task.CompletedTask);
        _silo.Options.StorageFactory = _ => _storage;
        _silo.AddProbe(_ => Substitute.For<IReadModel>());
        var projectionsManager = Substitute.For<IProjectionsManager>();
        projectionsManager.GetProjectionDefinitions().Returns([]);
        _silo.AddProbe(_ => projectionsManager);
        _silo.AddService(Substitute.For<IProjectionPipelineManager>());
        _silo.AddService(Substitute.For<KernelStorage>());
        _silo.AddService(Substitute.For<IReadModelSinkProvenance>());
        _silo.AddService<ISinkConfigurations>(DefaultSinkConfigurations.Instance);
        _manager = await _silo.CreateGrainAsync<ReadModelsManager>("store");
    }
}
