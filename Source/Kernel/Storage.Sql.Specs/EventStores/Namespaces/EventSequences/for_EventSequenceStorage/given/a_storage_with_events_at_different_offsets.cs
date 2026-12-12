// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given;

/// <summary>
/// Events whose occurred time is stored with different offsets, around a window of 10:00 to 12:00 UTC.
/// Comparing the stored text lexically would misplace the offset events (2 and 3).
/// </summary>
public class a_storage_with_events_at_different_offsets : an_event_sequence_storage
{
    protected static readonly DateTimeOffset _from = new(2025, 5, 5, 12, 0, 0, TimeSpan.FromHours(2));
    protected static readonly DateTimeOffset _to = new(2025, 5, 5, 12, 0, 0, TimeSpan.Zero);

    async Task Establish()
    {
        var result = await _storage.AppendManyWithNamedTags(
        [
            Event(0, new(2025, 5, 5, 9, 59, 59, TimeSpan.Zero)),
            Event(1, new(2025, 5, 5, 10, 30, 0, TimeSpan.Zero)),
            Event(2, new(2025, 5, 5, 13, 0, 0, TimeSpan.FromHours(2))),
            Event(3, new(2025, 5, 5, 11, 30, 0, TimeSpan.FromHours(-2))),
            Event(4, new(2025, 5, 5, 12, 0, 0, TimeSpan.Zero)),
            Event(5, new(2025, 5, 5, 10, 0, 0, TimeSpan.Zero))
        ]);
        result.IsSuccess.ShouldBeTrue();
    }

    static EventToAppendToStorage Event(ulong number, DateTimeOffset occurred) =>
        new(new EventSequenceNumber(number), EventSourceType.Default, new EventSourceId($"source-{number}"), EventStreamType.All, EventStreamId.Default, _eventType, CorrelationId.New(), [], [], [], occurred, new ExpandoObject(), EventHash.NotSet);
}
