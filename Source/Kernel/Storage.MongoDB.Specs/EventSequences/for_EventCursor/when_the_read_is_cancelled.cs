// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventCursor;

public class when_the_read_is_cancelled : Specification
{
    readonly CancellationTokenSource _cancellation = new();
    IEventConverter _converter;
    IAsyncCursor<Event> _driver;

    void Establish()
    {
        _converter = Substitute.For<IEventConverter>();
        _converter.ToAppendedEvent(Arg.Any<Event>()).Returns(call =>
            AppendedEvent.EmptyWithEventSequenceNumber(call.Arg<Event>().SequenceNumber));
        _driver = Substitute.For<IAsyncCursor<Event>>();
    }

    void Destroy() => _cancellation.Dispose();

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    async Task should_throw_between_two_batches(int budget)
    {
        _driver.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, true, false);
        _driver.Current.Returns([CreateEvent(0)]);
        using var cursor = CursorWith(budget);
        await cursor.MoveNext();
        await _cancellation.CancelAsync();

        (await Catch.Exception(async () => await cursor.MoveNext())).ShouldBeOfExactType<OperationCanceledException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    async Task should_throw_while_passing_empty_driver_batches(int budget)
    {
        var reads = 0;
        _driver.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            if (++reads == 2) _cancellation.Cancel();
            return reads < 5;
        });
        _driver.Current.Returns([]);
        using var cursor = CursorWith(budget);

        (await Catch.Exception(async () => await cursor.MoveNext())).ShouldBeOfExactType<OperationCanceledException>();
        reads.ShouldEqual(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    async Task should_report_no_more_events_after_the_end_was_reached(int budget)
    {
        _driver.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(false);
        using var cursor = CursorWith(budget);
        await cursor.MoveNext();
        await _cancellation.CancelAsync();

        (await cursor.MoveNext()).ShouldBeFalse();
    }

    [Fact]
    async Task should_report_no_events_without_a_driver_cursor()
    {
        await _cancellation.CancelAsync();
        using var cursor = new EventCursor(_converter, null, _cancellation.Token);

        (await cursor.MoveNext()).ShouldBeFalse();
    }

    EventCursor CursorWith(int budget) => new(_converter, _driver, _cancellation.Token) { MaxBytesPerReadBatch = budget };

    static Event CreateEvent(ulong number) => new(
        number,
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
}
