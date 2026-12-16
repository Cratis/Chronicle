// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Indexing.for_event_sequence_indexes;

[PerFactSpecificationLifecycle]
public class when_a_correlation_index_build_is_in_progress : Specification
{
    readonly TaskCompletionSource<CancellationToken> _buildStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<string> _buildCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IMongoCollection<Event> _collection;
    IMongoDatabase _mongo;

    void Establish()
    {
        _mongo = Substitute.For<IMongoDatabase>();
        _mongo.Client.Settings.Returns(new MongoClientSettings());
        _collection = Substitute.For<IMongoCollection<Event>>();
        _mongo.GetCollection<Event>(Arg.Any<string>(), Arg.Any<MongoCollectionSettings>()).Returns(_collection);
        var indexes = Substitute.For<IMongoIndexManager<Event>>();
        _collection.Indexes.Returns(indexes);
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        indexes.ListAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(cursor));
        indexes.CreateOneAsync(Arg.Is<CreateIndexModel<Event>>(model => model.Options.Name == "correlationId"), Arg.Any<CreateOneIndexOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _buildStarted.TrySetResult(call.Arg<CancellationToken>());
                return _buildCompleted.Task;
            });
    }

    [Fact]
    async Task should_finish_first_use_without_waiting_for_the_build()
    {
        using var stopping = new CancellationTokenSource();
        var connections = Substitute.For<IMongoDBStorageConnections>();
        connections.GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(_mongo);
        using var database = new EventStoreNamespaceDatabase("index-policy", "default", Substitute.For<IMongoDBClientManager>(), Options.Create(new MongoDBOptions()), connections: connections)
        {
            ApplicationStopping = stopping.Token
        };
        try
        {
            await database.EnsureIndexesForEventSequence(EventSequenceId.Log).WaitAsync(TimeSpan.FromSeconds(5));
            (await _buildStarted.Task.WaitAsync(TimeSpan.FromSeconds(5))).ShouldEqual(stopping.Token);
            _buildCompleted.Task.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            _buildCompleted.TrySetResult("correlationId");
        }
    }

    [Fact]
    async Task should_await_offline_creation_with_only_the_schema_commands_cancellation_token()
    {
        using var command = new CancellationTokenSource();
        var migration = EventStoreNamespaceDatabase.PrepareEventIndexes(_collection, EventStoreNamespaceDatabase.DesiredEventIndexes(), NullLogger.Instance, command.Token);
        try
        {
            (await _buildStarted.Task.WaitAsync(TimeSpan.FromSeconds(5))).ShouldEqual(command.Token);
            migration.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            _buildCompleted.TrySetResult("correlationId");
            await migration.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
