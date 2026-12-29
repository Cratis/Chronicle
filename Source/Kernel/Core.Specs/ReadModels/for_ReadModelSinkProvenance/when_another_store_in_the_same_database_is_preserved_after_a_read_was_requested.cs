// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Grpc.Core;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

public class when_another_store_in_the_same_database_is_preserved_after_a_read_was_requested : given.a_running_inventory
{
    static readonly EventStoreName _other = "other";
    static readonly EventStoreNamespaceName _unlistedNamespace = "not-listed-yet";
    Exception? _error;

    void Establish()
    {
        // The requested namespace has restricted evidence. The other event store has none, but shares its database.
        var other = Substitute.For<IEventStoreStorage>();
        other.ReadModels.GetAll().Returns(Task.FromResult<IEnumerable<ReadModelDefinition>>([_model]));
        other.Projections.GetAll().Returns(Task.FromResult<IEnumerable<ProjectionDefinition>>([_projection]));
        other.Namespaces.GetAll().Returns(Task.FromResult<IEnumerable<NamespaceState>>([]));
        other.IsSinkProvenanceInventoryComplete().Returns(true);
        var scope = Substitute.For<IEventStoreNamespaceStorage>();
        scope.Sinks.GetProvenance(Arg.Any<ReadModelDefinition>()).Returns(Marker(_unlistedNamespace));
        other.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(scope);
        _storage.GetEventStore(_other).Returns(other);
        _projections = [_projection with { EventSequenceId = "system" }];
    }

    async Task Because()
    {
        var waiting = _provenance.Preserve(_stores[1]);
        var read = Catch.Exception(() => _provenance.EnsureReadable(_stores[0], _unlistedNamespace, _model));
        var later = _provenance.Preserve(_other);
        _release.SetResult();
        await Finish(_running, waiting, read, later);
        _error = await read;
    }

    [Fact] void should_refuse_the_read() => (_error is RpcException { StatusCode: StatusCode.PermissionDenied }).ShouldBeTrue();
    [Fact] void should_not_let_the_other_store_join_the_inventory_ahead_of_the_read() => _inventories.Count.ShouldEqual(4);
}
