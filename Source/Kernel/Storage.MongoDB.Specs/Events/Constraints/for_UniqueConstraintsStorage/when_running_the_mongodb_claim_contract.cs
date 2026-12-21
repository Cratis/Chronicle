// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Events.Constraints.for_UniqueConstraintsStorage;

[Collection(MongoDBCollection.Name)]
public class when_running_the_mongodb_claim_contract(MongoDBFixture fixture) : UniqueConstraintsStorageContract
{
    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    IMongoClient _client;

    protected override Task<IUniqueConstraintsStorage> CreateStorage()
    {
        _client = new MongoClient(fixture.ConnectionString);
        var database = _client.GetDatabase(_databaseName);
        var namespaceDatabase = Substitute.For<IEventStoreNamespaceDatabase>();
        namespaceDatabase.GetCollection<UniqueConstraintIndex>(Arg.Any<string>()).Returns(call => database.GetCollection<UniqueConstraintIndex>(call.ArgAt<string>(0)));
        return Task.FromResult<IUniqueConstraintsStorage>(new UniqueConstraintsStorage(namespaceDatabase, EventSequenceId.Log, NullLogger<UniqueConstraintsStorage>.Instance));
    }

    protected override Task DestroyStorage() => _client.DropDatabaseAsync(_databaseName);
}
