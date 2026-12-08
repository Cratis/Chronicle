// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage.Projections;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orleans.TestKit;
using StorageRoot = Cratis.Chronicle.Storage.IStorage;

namespace Cratis.Chronicle.Projections.for_Projection.given;

public class a_projection_with_a_failing_definition_save : Specification
{
    protected readonly InvalidOperationException _writeFailure = new("save failed");
    protected IProjectionDefinitionsStorage _definitions;
    protected ProjectionDefinition _original;
    protected ProjectionDefinition _incoming;
    protected ProjectionDefinition _persisted;
    protected Projection _grain;

    protected virtual bool CommitBeforeFailure => false;

    async Task Establish()
    {
        var key = new ProjectionKey("the-projection", "the-event-store");
        _original = for_ProjectionsManager.given.a_projections_manager_grain.CreateDefinition(key.ProjectionId, "the-read-model") with { Version = "1.0.0" };
        _incoming = _original with { Version = "2.0.0" };
        _persisted = _original;
        var storage = Substitute.For<StorageRoot>();
        _definitions = storage.GetEventStore(key.EventStore).Projections;
        _definitions.Has(key.ProjectionId).Returns(true);
        _definitions.Get(key.ProjectionId).Returns(_ => _persisted);
        _definitions.FindOrDefault(key.ProjectionId).Returns(_ => Task.FromResult<ProjectionDefinition?>(_persisted));
        _definitions.Save(_incoming).Returns(_ => FailSave(), _ => CompleteSave());
        _grain = await CreateGrain(storage, key);
    }

    async Task<Projection> CreateGrain(StorageRoot storage, ProjectionKey key)
    {
        var options = Options.Create(new ChronicleOptions { Features = new Features { SkipUnchangedProjectionDefinitionWrites = true } });
        var provider = new ProjectionDefinitionStorageProvider(storage, TimeProvider.System, Substitute.For<IReadModelSinkProvenance>(), options);
        var grainStorage = new provider_backed_storage<ProjectionDefinition>(provider, GrainId.Create("projection", key.ToString()));
        await grainStorage.ReadStateAsync();
        var silo = new TestKitSilo();
        silo.Options.StorageFactory = _ => grainStorage;
        var comparer = new ObjectComparer();
        silo.AddService<IObjectComparer>(comparer);
        silo.AddService<IProjectionDefinitionComparer>(new ProjectionDefinitionComparer(storage, comparer, NullLogger<ProjectionDefinitionComparer>.Instance));
        silo.AddService(Substitute.For<IProjectionFactory>());
        silo.AddService(storage);
        silo.AddService(options);
        return await silo.CreateGrainAsync<Projection>(key.ToString());
    }

    Task FailSave()
    {
        if (CommitBeforeFailure) _persisted = _incoming;
        return Task.FromException(_writeFailure);
    }

    Task CompleteSave()
    {
        _persisted = _incoming;
        return Task.CompletedTask;
    }
}
