// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage;

public class when_reading_with_a_limit_of_zero : given.an_event_sequence_storage
{
    void Establish()
    {
        // MongoDB treats a limit of zero as no limit, so a find that gets this far answers with events.
        var driverCursor = Substitute.For<IAsyncCursor<Event>>();
        driverCursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        driverCursor.Current.Returns([null!]);
        _collection.WithReadConcern(Arg.Any<ReadConcern>()).Returns(_collection);
        _collection.WithReadPreference(Arg.Any<ReadPreference>()).Returns(_collection);
        _collection.FindAsync(Arg.Any<FilterDefinition<Event>>(), Arg.Any<FindOptions<Event, Event>>(), Arg.Any<CancellationToken>())
            .Returns(driverCursor);
        _converter.ToAppendedEvent(Arg.Any<Event>()).Returns(AppendedEvent.Empty());
    }

    [Theory]
    [InlineData(nameof(EventSequenceStorage.GetEventsWithLimit))]
    [InlineData(nameof(EventSequenceStorage.GetPage))]
    async Task should_not_return_any_events(string operation)
    {
        using var cursor = await Read(operation);
        var events = new List<AppendedEvent>();
        while (await cursor.MoveNext())
        {
            events.AddRange(cursor.Current);
        }
        events.ShouldBeEmpty();
    }

    Task<IEventCursor> Read(string operation) => operation switch
    {
        nameof(EventSequenceStorage.GetEventsWithLimit) => _storage.GetEventsWithLimit(EventSequenceNumber.First, 0),
        nameof(EventSequenceStorage.GetPage) => _storage.GetPage(EventSequenceQueryCriteria.Empty, 0, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(operation))
    };
}
