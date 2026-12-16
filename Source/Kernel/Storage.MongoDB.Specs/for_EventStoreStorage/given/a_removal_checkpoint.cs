// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.MongoDB.Namespaces;
using Cratis.Chronicle.Storage.Namespaces;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreStorage.given;

public class a_removal_checkpoint : an_event_store_storage
{
    protected NamespaceLifecycle _removal;

    protected static Task<IAsyncCursor<BsonDocument>> CursorFor(NamespaceLifecycle checkpoint)
    {
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        cursor.Current.Returns([NamespaceLifecycleDocument.Encode(checkpoint)]);
        cursor.MoveNextAsync(default).Returns(Task.FromResult(true), Task.FromResult(false));
        return Task.FromResult(cursor);
    }

    protected void ReadLifecycle(NamespaceLifecycle? afterFirstRead = null)
    {
        var collection = _eventStoreDatabase.GetCollection<BsonDocument>(WellKnownCollectionNames.NamespaceLifecycles);
        collection.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), default)
            .Returns(_ => CursorFor(_removal), _ => CursorFor(afterFirstRead ?? _removal));
    }

    void Establish()
    {
        var now = DateTimeOffset.UtcNow;
        _removal = (NamespaceLifecycle.Open("tenant", NamespaceIncarnationId.New(), now).BeginRemoval(Guid.NewGuid(), now) with
        {
            Stage = NamespaceRemovalStage.Drop
        }).BeginAttempt(now);
    }
}
