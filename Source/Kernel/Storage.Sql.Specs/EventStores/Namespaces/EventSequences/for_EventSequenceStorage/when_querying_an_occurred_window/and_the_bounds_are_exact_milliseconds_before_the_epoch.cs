// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_querying_an_occurred_window;

/// <summary>
/// Before the Unix epoch, a bound on an exact millisecond keeps the event at the inclusive lower bound and leaves out
/// the event at the exclusive upper bound, as it does after the epoch.
/// </summary>
public class and_the_bounds_are_exact_milliseconds_before_the_epoch : given.an_event_sequence_storage
{
    static readonly DateTimeOffset _from = DateTimeOffset.UnixEpoch.AddMilliseconds(-2);
    static readonly DateTimeOffset _to = DateTimeOffset.UnixEpoch.AddMilliseconds(-1);
    IEnumerable<ulong> _sequenceNumbers;

    async Task Establish()
    {
        var result = await _storage.AppendManyWithNamedTags(
        [
            Event(0, DateTimeOffset.UnixEpoch.AddMilliseconds(-3)),
            Event(1, _from),
            Event(2, _to),
            Event(3, DateTimeOffset.UnixEpoch)
        ]);
        result.IsSuccess.ShouldBeTrue();
    }

    async Task Because()
    {
        using var page = await _storage.GetPage(new() { OccurredFrom = _from, OccurredTo = _to }, 0, 10);
        await page.MoveNext();
        _sequenceNumbers = page.Current.Select(_ => _.Context.SequenceNumber.Value).ToArray();
    }

    [Fact] void should_return_only_the_event_at_the_lower_bound() => _sequenceNumbers.ShouldEqual([1UL]);

    static EventToAppendToStorage Event(ulong number, DateTimeOffset occurred) =>
        new(new EventSequenceNumber(number), EventSourceType.Default, new EventSourceId($"source-{number}"), EventStreamType.All, EventStreamId.Default, _eventType, CorrelationId.New(), [], [], [], occurred, new ExpandoObject(), EventHash.NotSet);
}
