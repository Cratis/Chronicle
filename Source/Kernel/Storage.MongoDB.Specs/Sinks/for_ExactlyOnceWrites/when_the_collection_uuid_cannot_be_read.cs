// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

public class when_the_collection_uuid_cannot_be_read : Specification
{
    const string Container = "things";

    Exception? _notAllowed;
    Exception? _notReturned;

    async Task Because()
    {
        var connection = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        var unauthorized = new MongoCommandException(connection, "not authorized", [], new BsonDocument("code", 13));
        var refusing = Database();
        refusing
            .ListCollectionsAsync(Arg.Any<ListCollectionsOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IAsyncCursor<BsonDocument>>(unauthorized));

        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(true), Task.FromResult(false));
        cursor.Current.Returns([new BsonDocument("name", Container)]);
        var silent = Database();
        silent
            .ListCollectionsAsync(Arg.Any<ListCollectionsOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(cursor));

        _notAllowed = await Catch.Exception(() => CollectionIdentity.GetStateForExactlyOnceWrite(refusing, Container, "promoting"));
        _notReturned = await Catch.Exception(() => CollectionIdentity.GetStateForExactlyOnceWrite(silent, Container, "promoting"));
    }

    [Fact] void should_refuse_a_credential_that_may_not_list_collections() => _notAllowed.ShouldBeOfExactType<CollectionIdentityUnavailable>();
    [Fact] void should_name_the_privilege_to_grant() => _notAllowed!.Message.ShouldContain("listCollections");
    [Fact] void should_refuse_a_collection_without_a_uuid() => _notReturned.ShouldBeOfExactType<CollectionIdentityUnavailable>();

    static IMongoDatabase Database()
    {
        var database = Substitute.For<IMongoDatabase>();
        database.DatabaseNamespace.Returns(new DatabaseNamespace("read-models"));
        return database;
    }
}
