// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_reading_cursor_batches;

public class and_the_read_is_cancelled_after_the_last_batch : given.a_recorded_multi_batch_sequence
{
    readonly CancellationTokenSource _cancellation = new();
    IEventCursor _cursor;
    bool _moved;

    async Task Because()
    {
        _cursor = await _storage.GetFromSequenceNumber(EventSequenceNumber.First, _matching, cancellationToken: _cancellation.Token);
        while (await _cursor.MoveNext())
        {
            _read.AddRange(_cursor.Current.Select(@event => @event.Context.SequenceNumber.Value));
        }

        await _cancellation.CancelAsync();
        _moved = await _cursor.MoveNext();
    }

    void Destroy()
    {
        _cursor.Dispose();
        _cancellation.Dispose();
    }

    [Fact] void should_have_read_every_event() => _read.Count.ShouldEqual(MatchingCount);
    [Fact] void should_report_that_there_are_no_more_events() => _moved.ShouldBeFalse();
}
