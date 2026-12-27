// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_reading_cursor_batches;

public class and_the_read_is_cancelled_between_two_batches : given.a_recorded_multi_batch_sequence
{
    readonly CancellationTokenSource _cancellation = new();
    IEventCursor _cursor;
    Exception _error;

    async Task Because()
    {
        _cursor = await _storage.GetFromSequenceNumber(EventSequenceNumber.First, _matching, cancellationToken: _cancellation.Token);
        await _cursor.MoveNext();
        await _cancellation.CancelAsync();
        _error = await Catch.Exception(async () => await _cursor.MoveNext());
    }

    void Destroy()
    {
        _cursor.Dispose();
        _cancellation.Dispose();
    }

    [Fact] void should_report_the_read_as_cancelled() => _error.ShouldBeOfExactType<OperationCanceledException>();
}
