// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Events.Constraints.for_UniqueConstraintsStorage.given;

public abstract class controllable_unique_constraint_indexes : Specification
{
    protected readonly TimeSpan _backoff = TimeSpan.FromSeconds(30);
    protected readonly ManualTime _time = new();
    protected IMongoIndexManager<UniqueConstraintIndex> _indexes;
    IMongoCollection<UniqueConstraintIndex> _collection;
    UniqueConstraintsStorage _storage;
    UniqueConstraintDefinition _definition;

    protected Task Save(CancellationToken cancellationToken = default) =>
        _storage.Save("owner", _definition, 1, "value", cancellationToken: cancellationToken).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

    protected void SetUpIndexCreation(Func<CancellationToken, Task<IEnumerable<string>>> create) =>
        _indexes.CreateManyAsync(Arg.Any<IEnumerable<CreateIndexModel<UniqueConstraintIndex>>>(), Arg.Any<CancellationToken>())
            .Returns(call => create(call.Arg<CancellationToken>()));

    protected Task ShouldHaveCreatedIndexes(int count) =>
        _indexes.Received(count).CreateManyAsync(Arg.Any<IEnumerable<CreateIndexModel<UniqueConstraintIndex>>>(), Arg.Any<CancellationToken>());

    protected Task ShouldHaveSaved(int count) => _collection.Received(count).UpdateOneAsync(
        Arg.Any<FilterDefinition<UniqueConstraintIndex>>(),
        Arg.Any<UpdateDefinition<UniqueConstraintIndex>>(),
        Arg.Any<UpdateOptions>(),
        Arg.Any<CancellationToken>());

    static IAsyncCursor<BsonDocument> ListIndexes()
    {
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        cursor.Current.Returns([new BsonDocument("name", "subject")]);
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        return cursor;
    }

    void Establish()
    {
        _definition = new("unique", []);
        _collection = Substitute.For<IMongoCollection<UniqueConstraintIndex>>();
        _indexes = Substitute.For<IMongoIndexManager<UniqueConstraintIndex>>();
        _collection.Indexes.Returns(_indexes);
        _collection.CollectionNamespace.Returns(new CollectionNamespace("test", $"{EventSequenceId.Log}+{_definition.Name}+constraint"));
        _indexes.ListAsync(Arg.Any<CancellationToken>()).Returns(_ => ListIndexes());
        var database = Substitute.For<IEventStoreNamespaceDatabase>();
        database.GetCollection<UniqueConstraintIndex>(Arg.Any<string>()).Returns(_collection);
        _storage = new(database, EventSequenceId.Log, NullLogger<UniqueConstraintsStorage>.Instance, _time, _backoff);
    }

    protected sealed class ManualTime : TimeProvider
    {
        long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _timestamp;

        public void Advance(TimeSpan duration) => _timestamp += duration.Ticks;
    }
}
