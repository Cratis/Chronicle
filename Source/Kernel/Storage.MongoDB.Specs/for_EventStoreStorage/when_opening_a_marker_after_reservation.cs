// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreStorage;

public class when_opening_a_marker_after_reservation : given.a_removal_checkpoint
{
    protected override bool SeparateRecreatedNamespaceData => true;

    [Fact]
    public async Task should_open_the_marker_at_the_location_written_after_acquiring_it()
    {
        var marker = _storage.GetNamespaceMarker(_removal.Namespace);
        var prepared = NamespaceLifecycle.Open(_removal.Namespace, NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch) with { StorageName = "tenant~#2" };
        var lifecycles = _eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.NamespaceLifecycles);
        lifecycles.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), default)
            .Returns(_ => CursorFor(prepared));
        var markers = _eventStoreDatabase.GetNamespaceDatabase(_removal.Namespace).GetCollection<BsonDocument>(WellKnownCollectionNames.NamespaceMarker);
        markers.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), default)
            .Returns(Substitute.For<IAsyncCursor<BsonDocument>>());

        (await marker.TryOpen(prepared.Incarnation, _removal.Incarnation)).ShouldBeTrue();
        _eventStoreDatabase.OpenedCheckpoint!.StorageName.ShouldEqual("tenant~#2");
    }
}
