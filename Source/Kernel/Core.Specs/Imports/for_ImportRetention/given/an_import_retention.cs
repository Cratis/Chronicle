// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Imports.for_Import.given;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Imports;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ImportsStorage = Cratis.Chronicle.Storage.InMemory.Imports.ImportStorage;

namespace Cratis.Chronicle.Imports.for_ImportRetention.given;

public class an_import_retention : Specification
{
    protected const string EventStore = "store";
    protected const string Namespace = "namespace";
    protected readonly SettableTime _time = new() { Now = DateTimeOffset.UtcNow };
    protected readonly ImportsStorage _imports = new();
    protected readonly Dictionary<ImportId, IImport> _grains = [];
    protected IStorage _storage;
    protected IEventStoreStorage _eventStoreStorage;
    protected ImportRetention _retention;
    ILifecycleObserver _lifecycleObserver;

    protected virtual TimeSpan SweepInterval => TimeSpan.FromMinutes(15);

    protected DateTimeOffset LongAgo => _time.Now - TimeSpan.FromHours(25);

    void Establish()
    {
        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        namespaceStorage.Imports.Returns(_imports);
        var namespaces = Substitute.For<INamespaceStorage>();
        namespaces.GetAll().Returns([new NamespaceState(Namespace, DateTimeOffset.UnixEpoch)]);
        _eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _eventStoreStorage.Namespaces.Returns(namespaces);
        _eventStoreStorage.GetNamespace(Namespace).Returns(namespaceStorage);
        _storage = Substitute.For<IStorage>();
        _storage.GetEventStores().Returns([(EventStoreName)EventStore]);
        _storage.GetEventStore(EventStore).Returns(_eventStoreStorage);

        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IImport>(Arg.Any<string>(), Arg.Any<string?>()).Returns(call => _grains[ImportKey.Parse(call.ArgAt<string>(0)).ImportId]);
        var options = new ChronicleOptions { Imports = new() { RetentionSweepInterval = SweepInterval } };
        _retention = new(_storage, grainFactory, Options.Create(options), NullLogger<ImportRetention>.Instance, _time);
    }

    void Destroy() => _retention.Dispose();

    protected async Task<ImportId> Import(ImportState state, DateTimeOffset lastActivity, ulong? commitStartedAt = null)
    {
        var id = ImportId.New();
        var record = new ImportRecord(id, EventSequenceId.Log, OnInvalidEvent.Reject, lastActivity) { State = state, LastActivity = lastActivity, CommitStartedAt = commitStartedAt };
        await _imports.Save(record);
        _grains[id] = Substitute.For<IImport>();
        _grains[id].Get().Returns(record);
        return id;
    }

    protected Task StartWithTheSilo()
    {
        var lifecycle = Substitute.For<ISiloLifecycle>();
        lifecycle
            .When(_ => _.Subscribe(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<ILifecycleObserver>()))
            .Do(call => _lifecycleObserver = call.Arg<ILifecycleObserver>());
        _retention.Participate(lifecycle);
        return _lifecycleObserver.OnStart(CancellationToken.None);
    }

    protected Task StopWithTheSilo() => _lifecycleObserver.OnStop(CancellationToken.None);
}
