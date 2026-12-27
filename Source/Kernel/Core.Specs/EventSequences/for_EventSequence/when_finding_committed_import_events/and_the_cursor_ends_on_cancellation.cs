// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_finding_committed_import_events;

public class and_the_cursor_ends_on_cancellation : Specification
{
    readonly CancellationTokenSource _cancel = new();
    readonly ImportId _importId = ImportId.New();
    IEventSequenceStorage _storage;
    Exception? _error;

    void Establish()
    {
        _storage = Substitute.For<IEventSequenceStorage>();
        _storage.GetTailSequenceNumber().Returns(new EventSequenceNumber(1));
        var cursor = Substitute.For<IEventCursor>();
        cursor.Current.Returns(new[] { AppendedEvent.EmptyWithEventSequenceNumber(EventSequenceNumber.First) });
        cursor.MoveNext().Returns(_ => Task.FromResult(true), async _ =>
        {
            await _cancel.CancelAsync();
            return false;
        });
        _storage.GetRange(EventSequenceNumber.First, 1, cancellationToken: _cancel.Token).Returns(cursor);
    }

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(() =>
        EventSequence.FindCommittedImportEvents(_storage, _importId, EventSequenceNumber.First, [0], cancellationToken: _cancel.Token));

    void Destroy() => _cancel.Dispose();

    [Fact] void should_not_report_the_import_event_as_absent() => _error.ShouldBeOfExactType<OperationCanceledException>();
}
