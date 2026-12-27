// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeContainer;

public class when_creating_a_container_another_server_created : Specification
{
    const int NamespaceExists = 48;

    IMongoDatabase _database;
    Exception _error;

    void Establish()
    {
        _database = Substitute.For<IMongoDatabase>();
        var session = Substitute.For<IClientSessionHandle>();
        _database.Client.StartSessionAsync(Arg.Any<ClientSessionOptions>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(session));
        var connection = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        session.WithTransactionAsync(Arg.Any<Func<IClientSessionHandle, CancellationToken, Task<bool>>>(), Arg.Any<TransactionOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<bool>(new MongoCommandException(connection, "exists", new BsonDocument("create", "things"), new BsonDocument("code", NamespaceExists))));
    }

    async Task Because() => _error = await Catch.Exception(() => TextTimeContainer.Create(_database, "things"));

    [Fact] void should_leave_it_to_the_caller_to_read_its_format() => _error.ShouldBeNull();
}
