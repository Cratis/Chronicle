// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage;

public class when_opening_a_cursor_with_a_token : given.an_event_sequence_storage
{
    readonly CancellationTokenSource _cancellation = new();

    void Establish()
    {
        _collection.FindAsync(Arg.Any<FilterDefinition<Event>>(), Arg.Any<FindOptions<Event, Event>>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(Substitute.For<IAsyncCursor<Event>>()));
        _collection.WithReadConcern(Arg.Any<ReadConcern>()).Returns(_collection);
        _collection.WithReadPreference(Arg.Any<ReadPreference>()).Returns(_collection);
    }

    void Destroy() => _cancellation.Dispose();

    [Theory]
    [InlineData(nameof(IEventSequenceStorage.GetPage))]
    [InlineData(nameof(IEventSequenceStorage.GetWindow))]
    [InlineData(nameof(IEventSequenceStorage.ReadBackAppend))]
    [InlineData(nameof(IEventSequenceStorage.GetFromSequenceNumber))]
    [InlineData(nameof(IEventSequenceStorage.GetRange))]
    [InlineData(nameof(IEventSequenceStorage.GetEventsWithLimit))]
    async Task should_cancel_the_reading_with_the_callers_token(string operation)
    {
        using var cursor = await Open(operation);
        await _cancellation.CancelAsync();

        (await Catch.Exception(async () => await cursor.MoveNext())).ShouldBeOfExactType<OperationCanceledException>();
    }

    Task<IEventCursor> Open(string operation) => operation switch
    {
        nameof(IEventSequenceStorage.GetPage) => _storage.GetPage(new(), 0, 10, cancellationToken: _cancellation.Token),
        nameof(IEventSequenceStorage.GetWindow) => _storage.GetWindow(EventSequenceNumber.First, 10, 10, false, cancellationToken: _cancellation.Token),
        nameof(IEventSequenceStorage.ReadBackAppend) => _storage.ReadBackAppend(EventSequenceNumber.First, 10, _cancellation.Token),
        nameof(IEventSequenceStorage.GetFromSequenceNumber) => _storage.GetFromSequenceNumber(EventSequenceNumber.First, cancellationToken: _cancellation.Token),
        nameof(IEventSequenceStorage.GetRange) => _storage.GetRange(EventSequenceNumber.First, 10, cancellationToken: _cancellation.Token),
        _ => _storage.GetEventsWithLimit(EventSequenceNumber.First, 10, cancellationToken: _cancellation.Token)
    };
}
