// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Branches;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Branches.for_BranchStorageRemover.when_removing;

public class and_removing_the_event_store_data_fails : Specification
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");
    INamespaceRemover _namespaceRemover;
    ISink _sink;
    BranchStorageRemover _remover;
    Exception? _error;

    void Establish()
    {
        _namespaceRemover = Substitute.For<INamespaceRemover>();
        _namespaceRemover.Remove(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>()).Returns(Task.FromException(new InvalidOperationException("storage unavailable")));

        var storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage>();
        var @namespace = Substitute.For<IEventStoreNamespaceStorage>();
        var readModels = Substitute.For<IReadModelDefinitionsStorage>();
        var sinks = Substitute.For<ISinks>();
        _sink = Substitute.For<ISink>();
        storage.GetEventStore("shop").Returns(eventStore);
        eventStore.GetNamespace("tenant-a").Returns(@namespace);
        eventStore.ReadModels.Returns(readModels);
        readModels.GetAll().Returns([new ReadModelDefinition(
            "orders",
            "orders",
            "Order",
            ReadModelOwner.None,
            ReadModelSource.Unknown,
            ReadModelObserverType.NotSet,
            ReadModelObserverIdentifier.Unspecified,
            new(SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
            new Dictionary<ReadModelGeneration, Schemas.JsonSchema>(),
            [])]);
        @namespace.Sinks.Returns(sinks);
        @namespace.BranchTombstones.Returns(Substitute.For<IBranchTombstoneStorage>());
        sinks.GetWithoutProvisioning(Arg.Any<ReadModelDefinition>()).Returns(_sink);

        _remover = new BranchStorageRemover(storage, _namespaceRemover, NullLogger<BranchStorageRemover>.Instance);
    }

    async Task Because() => _error = await Catch.Exception(() => _remover.Remove("shop", _scope));

    [Fact] void should_not_fail() => _error.ShouldBeNull();
    [Fact] void should_remove_the_scope_s_namespace() => _namespaceRemover.Received(1).Remove("shop", _scope.ScopedNamespace);
    [Fact] void should_still_remove_the_suffixed_read_models() => _sink.Received(1).Remove(new ReadModelContainerName("orders~staging"));
}
