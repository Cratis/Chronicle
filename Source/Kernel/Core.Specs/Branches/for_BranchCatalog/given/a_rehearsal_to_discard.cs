// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.TestKit;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.given;

public class a_rehearsal_to_discard : a_branch_catalog
{
    protected BranchScope _scope;
    protected string _database;
    protected IStorage _storage;
    protected INamespaceRemover _namespaceRemover;
    protected IReadModelDefinitionsStorage _readModels;
    protected IObserverStateStorage _observers;
    protected ISink _sink;
    protected BranchStorageRemover _remover;
    protected BranchStorageCleanup _cleanup;
    protected BranchDescriptor _registered;
    protected HashSet<string> _containers;
    protected bool _namespaceExists;

    protected virtual RehearsalName Rehearsal => "Staging";

    async Task Establish()
    {
        _scope = BranchScope.ForRehearsal("tenant-a", Rehearsal);
        _database = $"shop+es+{_scope.ScopedNamespace}";
        _namespaceExists = true;
        _containers = ["orders", "orders~staging", "orders~preview"];
        _namespaceRemover = Substitute.For<INamespaceRemover>();
        _namespaceRemover.RemoveRehearsal("shop", _scope).Returns(_ =>
        {
            _namespaceExists = false;
            return Task.CompletedTask;
        });

        _storage = Substitute.For<IStorage>();
        _storage.GetEventStoreWithoutProvisioning("shop").Returns(_eventStoreStorage);
        _storage.VerifyRehearsalDatabaseOwnership("shop", _scope.ScopedNamespace, _database).Returns(Task.CompletedTask);
        var namespaces = Substitute.For<INamespaceStorage>();
        namespaces.GetAllWithoutProvisioning().Returns([]);
        _eventStoreStorage.Namespaces.Returns(namespaces);
        _eventStoreStorage.GetNamespaceDatabaseName(Arg.Any<EventStoreNamespaceName>(), Arg.Any<bool>()).Returns(call =>
            call.Arg<EventStoreNamespaceName>() == _scope.ScopedNamespace ? _database : null);
        _eventStoreStorage.HasOwnNamespaceData(_scope.ScopedNamespace).Returns(_ => _namespaceExists);
        _eventStoreStorage.NamespaceDataRemains(_scope.ScopedNamespace).Returns(_ => _namespaceExists);
        _observers = Substitute.For<IObserverStateStorage>();
        _observers.GetAllWithoutProvisioning().Returns([]);
        _branchNamespaceStorage.Observers.Returns(_observers);

        _readModels = Substitute.For<IReadModelDefinitionsStorage>();
        _readModels.GetAllWithoutProvisioning().Returns([ReadModel("orders")]);
        _eventStoreStorage.ReadModels.Returns(_readModels);

        var main = _eventStoreStorage.GetNamespace(_scope.Namespace);
        var sinks = Substitute.For<ISinks>();
        main.Sinks.Returns(sinks);
        _sink = Substitute.For<ISink>();
        sinks.GetWithoutProvisioning(Arg.Any<ReadModelDefinition>()).Returns(_sink);
        _sink.RemoveForRehearsalDiscard(Arg.Any<ReadModelContainerName>()).Returns(call =>
        {
            _containers.Remove(call.Arg<ReadModelContainerName>().Value);
            return Task.CompletedTask;
        });

        _remover = new BranchStorageRemover(_storage, _namespaceRemover, NullLogger<BranchStorageRemover>.Instance);
        var cleanupSilo = new TestKitSilo();
        cleanupSilo.AddService<IBranchStorageRemover>(_remover);
        cleanupSilo.AddProbe<IBranchCatalog>(_ => _catalog);
        _cleanup = await cleanupSilo.CreateGrainAsync<BranchStorageCleanup>(new BranchCatalogKey("shop", "tenant-a").ToString());
        _registered = await _catalog.RegisterRehearsal(_scope.Rehearsal!, allowMerge: true);
    }

    protected Task<RehearsalDiscardTargets> Discard(bool dryRun = false) => _cleanup.DiscardRehearsal(_scope.Rehearsal!, dryRun);

    protected static ReadModelDefinition ReadModel(string container) => new(
        container,
        container,
        container,
        ReadModelOwner.None,
        ReadModelSource.Unknown,
        ReadModelObserverType.NotSet,
        ReadModelObserverIdentifier.Unspecified,
        new(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
        new Dictionary<ReadModelGeneration, Schemas.JsonSchema>(),
        []);
}
