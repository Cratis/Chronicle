// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Branches;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Branches.for_BranchStorageRemover.given;

public class a_branch_storage_remover : Specification
{
    protected static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");
    protected static readonly BranchDescriptor _rehearsal = BranchDescriptor.ForRehearsal("Staging", true, DateTimeOffset.UnixEpoch)
        with { Status = BranchStatus.Merged, StorageRemovalPending = true };
    protected static readonly ReadModelContainerName _orders = "orders~staging";
    protected static readonly ReadModelContainerName _customers = "customers~staging";
    protected INamespaceRemover _namespaceRemover;
    protected IBranchCatalogStorage _catalog;
    protected ISink _sink;
    protected BranchStorageRemover _remover;

    async Task Establish()
    {
        _catalog = new Storage.InMemory.Branches.BranchCatalogStorage();
        await _catalog.Save(_rehearsal);
        _namespaceRemover = Substitute.For<INamespaceRemover>();
        var storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage>();
        var @namespace = Substitute.For<IEventStoreNamespaceStorage>();
        var sinks = Substitute.For<ISinks>();
        _sink = Substitute.For<ISink>();
        storage.GetEventStore("shop").Returns(eventStore);
        eventStore.GetNamespace("tenant-a").Returns(@namespace);
        eventStore.ReadModels.GetAll().Returns([ReadModel("orders"), ReadModel("customers")]);
        @namespace.Sinks.Returns(sinks);
        @namespace.Branches.Returns(_catalog);
        sinks.GetWithoutProvisioning(Arg.Any<ReadModelDefinition>()).Returns(_sink);
        _remover = new BranchStorageRemover(storage, _namespaceRemover, NullLogger<BranchStorageRemover>.Instance);
    }

    static ReadModelDefinition ReadModel(string name) => new(
        name,
        name,
        name,
        ReadModelOwner.None,
        ReadModelSource.Unknown,
        ReadModelObserverType.NotSet,
        ReadModelObserverIdentifier.Unspecified,
        new(SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
        new Dictionary<ReadModelGeneration, Schemas.JsonSchema>(),
        []);
}
