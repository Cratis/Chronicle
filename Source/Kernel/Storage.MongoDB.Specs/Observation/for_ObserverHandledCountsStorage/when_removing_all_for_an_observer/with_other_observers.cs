// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverHandledCountsStorage.when_removing_all_for_an_observer;

[Collection(MongoDBCollection.Name)]
public class with_other_observers(MongoDBFixture fixture) : Specification
{
    static readonly ObserverId _observer = "removed-observer";
    static readonly ObserverId _otherObserver = "other-observer";
    static readonly EventTypeId _eventType = "event-type";
    static readonly Key _firstPartition = "first";
    static readonly Key _secondPartition = "second";

    IMongoDatabase _database = default!;
    ObserverHandledCountsStorage _storage = default!;
    string _planSummary = default!;

    async Task Establish()
    {
        _database = new MongoClient(fixture.ConnectionString).GetDatabase(MongoDBSpecDatabaseNames.New());
        var collection = _database.GetCollection<ObserverPartitionCounts>(WellKnownCollectionNames.ObserverHandledCounts);
        var namespaceDatabase = Substitute.For<IEventStoreNamespaceDatabase>();
        namespaceDatabase.GetCollection<ObserverPartitionCounts>(WellKnownCollectionNames.ObserverHandledCounts).Returns(collection);
        _storage = new(namespaceDatabase);

        await _storage.Increment(_observer, _firstPartition, Counts(1));
        await _storage.Increment(_observer, _secondPartition, Counts(2));
        await _storage.Increment(_otherObserver, _firstPartition, Counts(3));
        await _storage.Increment(_otherObserver, _secondPartition, Counts(4));
        await _database.RunCommandAsync<BsonDocument>(new BsonDocument("profile", 2));
    }

    async Task Because()
    {
        await _storage.RemoveAllFor(_observer);
        var profile = await _database.GetCollection<BsonDocument>("system.profile").Find(new BsonDocument
        {
            { "ns", $"{_database.DatabaseNamespace.DatabaseName}.{WellKnownCollectionNames.ObserverHandledCounts}" },
            { "op", "remove" }
        }).FirstAsync();
        _planSummary = profile["planSummary"].AsString;
    }

    Task Destroy() => _database.Client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);

    static IReadOnlyDictionary<EventTypeId, EventCount> Counts(ulong count) =>
        new Dictionary<EventTypeId, EventCount> { [_eventType] = (EventCount)count };

    [Fact]
    async Task should_remove_both_partitions_for_the_observer()
    {
        (await _storage.GetFor(_observer, _firstPartition)).Count.ShouldEqual(0);
        (await _storage.GetFor(_observer, _secondPartition)).Count.ShouldEqual(0);
    }

    [Fact]
    async Task should_leave_the_other_observers_counts_unchanged()
    {
        (await _storage.GetFor(_otherObserver, _firstPartition))[_eventType].ShouldEqual((EventCount)3UL);
        (await _storage.GetFor(_otherObserver, _secondPartition))[_eventType].ShouldEqual((EventCount)4UL);
    }

    [Fact] void should_use_an_index_for_the_delete() => Assert.StartsWith("IXSCAN", _planSummary);
}
