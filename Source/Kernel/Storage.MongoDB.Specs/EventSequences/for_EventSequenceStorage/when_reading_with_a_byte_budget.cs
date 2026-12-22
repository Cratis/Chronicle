// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage;

public class when_reading_with_a_byte_budget : given.an_event_sequence_storage
{
    protected override long MaxBytesPerReadBatch => 1;

    void Establish()
    {
        var stored = new Event(
            0,
            CorrelationId.NotSet,
            [],
            [],
            EventType.Unknown.Id,
            DateTimeOffset.UnixEpoch,
            EventSourceType.Default,
            "source",
            EventStreamType.All,
            EventStreamId.Default,
            [],
            new Dictionary<string, BsonDocument> { ["1"] = new() },
            new Dictionary<string, string>(),
            []);
        var driverCursor = Substitute.For<IAsyncCursor<Event>>();
        driverCursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        driverCursor.Current.Returns([stored, stored with { SequenceNumber = 1 }]);
        _collection.WithReadConcern(Arg.Any<ReadConcern>()).Returns(_collection);
        _collection.WithReadPreference(Arg.Any<ReadPreference>()).Returns(_collection);
        _collection.FindAsync(Arg.Any<FilterDefinition<Event>>(), Arg.Is<FindOptions<Event, Event>>(options => options.BatchSize == 1000), Arg.Any<CancellationToken>())
            .Returns(driverCursor);
        _converter.ToAppendedEvent(Arg.Any<Event>()).Returns(AppendedEvent.Empty());
    }

    [Theory]
    [InlineData(nameof(EventSequenceStorage.GetPage))]
    [InlineData(nameof(EventSequenceStorage.GetWindow))]
    [InlineData(nameof(EventSequenceStorage.ReadBackAppend))]
    [InlineData(nameof(EventSequenceStorage.GetEventsWithLimit))]
    [InlineData(nameof(EventSequenceStorage.GetFromSequenceNumber))]
    [InlineData(nameof(EventSequenceStorage.GetRange))]
    async Task should_split_the_count_limited_find_batch(string operation)
    {
        using var cursor = await Read(operation);
        var batches = new List<int>();
        while (await cursor.MoveNext())
        {
            batches.Add(cursor.Current.Count());
        }
        batches.ShouldEqual([1, 1]);
    }

    Task<IEventCursor> Read(string operation) => operation switch
    {
        nameof(EventSequenceStorage.GetPage) => _storage.GetPage(EventSequenceQueryCriteria.Empty, 0, 2),
        nameof(EventSequenceStorage.GetWindow) => _storage.GetWindow(EventSequenceNumber.First, 1, 2, false),
        nameof(EventSequenceStorage.ReadBackAppend) => _storage.ReadBackAppend(EventSequenceNumber.First, 1),
        nameof(EventSequenceStorage.GetEventsWithLimit) => _storage.GetEventsWithLimit(EventSequenceNumber.First, 2),
        nameof(EventSequenceStorage.GetFromSequenceNumber) => _storage.GetFromSequenceNumber(EventSequenceNumber.First),
        nameof(EventSequenceStorage.GetRange) => _storage.GetRange(EventSequenceNumber.First, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(operation))
    };
}
