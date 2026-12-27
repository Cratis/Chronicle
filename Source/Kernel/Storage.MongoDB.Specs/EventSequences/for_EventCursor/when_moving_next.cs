// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventCursor;

public class when_moving_next : Specification
{
    [Theory]
    [InlineData(0, "0,1,2,3|4")]
    [InlineData(50, "0,1|2|3|4")]
    async Task should_deliver_events_once_and_in_order(int budget, string expected) =>
        (await ReadBatches(budget, [CreateEvent(0), CreateEvent(1), WithLargeGeneration(2), WithLargeRevision(3)], [CreateEvent(4)]))
            .ShouldEqual(expected);

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    async Task should_read_on_past_an_empty_driver_batch(int budget) =>
        (await ReadBatches(budget, [CreateEvent(0), CreateEvent(1)], [], [CreateEvent(2)])).ShouldEqual("0,1|2");

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    async Task should_have_no_current_events_after_the_last_batch(int budget)
    {
        using var cursor = new EventCursor(Converter(), DriverCursor([CreateEvent(0)])) { MaxBytesPerReadBatch = budget };
        await cursor.MoveNext();
        (await cursor.MoveNext()).ShouldBeFalse();
        cursor.Current.ShouldBeEmpty();
    }

    static async Task<string> ReadBatches(int budget, params Event[][] driverBatches)
    {
        using var cursor = new EventCursor(Converter(), DriverCursor(driverBatches)) { MaxBytesPerReadBatch = budget };
        var batches = new List<string>();
        while (await cursor.MoveNext())
        {
            batches.Add(string.Join(',', cursor.Current.Select(@event => @event.Context.SequenceNumber.Value)));
        }
        return string.Join('|', batches);
    }

    static IEventConverter Converter()
    {
        var converter = Substitute.For<IEventConverter>();
        converter.ToAppendedEvent(Arg.Any<Event>()).Returns(call =>
            AppendedEvent.EmptyWithEventSequenceNumber(call.Arg<Event>().SequenceNumber));
        return converter;
    }

    static IAsyncCursor<Event> DriverCursor(params Event[][] driverBatches)
    {
        var inner = Substitute.For<IAsyncCursor<Event>>();
        var index = -1;
        inner.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(_ => ++index < driverBatches.Length);
        inner.Current.Returns(_ => index < driverBatches.Length ? driverBatches[index] : null!);
        return inner;
    }

    static Event WithLargeGeneration(ulong number) => CreateEvent(number) with
    {
        Content = new Dictionary<string, BsonDocument> { ["1"] = new(), ["2"] = new("text", new string('a', 100)) }
    };

    static Event WithLargeRevision(ulong number) => CreateEvent(number) with
    {
        Revisions = [new(
            EventTypeGeneration.First,
            CorrelationId.NotSet,
            [],
            IdentityId.NotSet,
            DateTimeOffset.UnixEpoch,
            new Dictionary<string, BsonDocument> { ["1"] = new("text", new string('b', 100)) },
            new Dictionary<string, string>())]
    };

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
