// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

public class when_reading_a_system_store_read_model_in_a_database_with_a_restricted_producer : given.a_provenance_inventory
{
    Exception? _error;

    void Establish()
    {
        EventStoreName other = "other";
        var store = Substitute.For<IEventStoreStorage>();
        _storage.GetEventStores().Returns(Task.FromResult<IEnumerable<EventStoreName>>([Store, other]));
        _storage.GetEventStore(other).Returns(store);
        store.ReadModels.GetAll().Returns(Task.FromResult<IEnumerable<ReadModelDefinition>>([_model]));
        store.Projections.GetAll().Returns(Task.FromResult<IEnumerable<ProjectionDefinition>>([_projection with { Owner = ProjectionOwner.Server, EventSequenceId = "system" }]));
        store.Namespaces.GetAll().Returns(Task.FromResult<IEnumerable<NamespaceState>>([new("another-namespace", DateTimeOffset.UnixEpoch)]));
        var scope = Substitute.For<IEventStoreNamespaceStorage>();
        scope.Sinks.GetProvenance(Arg.Any<ReadModelDefinition>()).Returns(Marker(EventStoreNamespaceName.Default));
        store.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(scope);
    }

    async Task Because() => _error = await Catch.Exception(() => _provenance.EnsureReadable(EventStoreName.System, EventStoreNamespaceName.Default, _model));

    [Fact] void should_not_refuse_the_kernel_own_store() => _error.ShouldBeNull();
}
