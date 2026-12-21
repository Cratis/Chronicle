// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Events;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_redacting_an_event_source;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_events_span_multiple_driver_batches(ReplicaSetMongoDBFixture fixture) : given.a_replica_set_event_sequence_storage(fixture)
{
    static readonly EventSourceId _source = "redacted-source";
    readonly ConcurrentQueue<int> _writeBatchSizes = new();

    async Task Establish() => await _collection.InsertManyAsync(Enumerable.Range(0, 1001).Select(number => new Event(
        (ulong)number,
        CorrelationId.NotSet,
        [],
        [],
        _eventType.Id,
        DateTimeOffset.UnixEpoch,
        EventSourceType.Default,
        _source,
        EventStreamType.All,
        EventStreamId.Default,
        [],
        new Dictionary<string, BsonDocument> { ["1"] = new() },
        new Dictionary<string, string>(),
        [])));

    async Task Because() => await _storage.Redact(_source, "reason", null, CorrelationId.New(), [], [], DateTimeOffset.UtcNow);

    [Fact] void should_write_one_update_batch_per_count_limited_read() => _writeBatchSizes.ToArray().ShouldEqual([1000, 1]);

    protected override void ConfigureClient(MongoClientSettings settings) =>
        settings.ClusterConfigurator = builder => builder.Subscribe<CommandStartedEvent>(command =>
        {
            if (command.CommandName == "update")
            {
                _writeBatchSizes.Enqueue(command.Command["updates"].AsBsonArray.Count);
            }
        });
}
