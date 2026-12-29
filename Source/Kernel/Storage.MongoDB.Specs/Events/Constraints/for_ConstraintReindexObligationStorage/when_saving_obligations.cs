// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Events.Constraints.for_ConstraintReindexObligationStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_saving_obligations(ReplicaSetMongoDBFixture fixture) : ConstraintReindexObligationStorageContract
{
    IMongoClient _client;
    IMongoDatabase _database;

    void Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        _database = _client.GetDatabase(MongoDBSpecDatabaseNames.New());
    }

    protected override IEventStoreStorage OpenEventStore()
    {
        var database = Substitute.For<IEventStoreDatabase>();
        database.GetCollection<BsonDocument>(Arg.Any<string>()).Returns(call => _database.GetCollection<BsonDocument>(call.Arg<string>()));
        return new EventStoreStorage(
            "orders",
            database,
            Substitute.For<Json.IExpandoObjectConverter>(),
            new JsonSerializerOptions(),
            _ => new Chronicle.Storage.Sinks.Sinks("orders", "default", new KnownInstancesOf<ISinkFactory>([])),
            Substitute.For<Choreography.Storage.IJobsStorage>(),
            Options.Create(new ChronicleOptions()),
            NullLoggerFactory.Instance);
    }

    Task Destroy() => _client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
}
