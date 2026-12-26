// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.when_performing;

public class and_the_cursor_ends_on_cancellation : for_ReindexConstraintsStep.given.a_handoff_reindex_step
{
    readonly CancellationTokenSource _cancel = new();

    void Establish()
    {
        _cancellationToken = _cancel.Token;
        _state.Changes = [.. _state.Changes, new("closing", true, [ConstraintChangeType.EventAdded])];
        var cursor = Substitute.For<IEventCursor>();
        cursor.Current.Returns(new[] { _events[0], Event("Closed", 1, Payload("period", "April")) });
        cursor.MoveNext().Returns(_ => Task.FromResult(true), async _ =>
        {
            await _cancel.CancelAsync();
            return false;
        });
        _eventsStorage.Configure().GetFromSequenceNumber(EventSequenceNumber.First, eventTypes: Arg.Any<IEnumerable<EventType>>(), cancellationToken: Arg.Any<CancellationToken>()).Returns(cursor);
    }

    async Task Because() => await Perform();

    void Destroy() => _cancel.Dispose();

    [Fact] void should_cancel_the_step() => _result.Match(result => result.TryGetError(out var error) && error.Cancelled, _ => false).ShouldBeTrue();
    [Fact] async Task should_not_write_the_staged_closure() => (await _rows.GetForOwner(_closing.Name.Value)).ShouldBeEmpty();
    [Fact] async Task should_report_partial_progress() => await _sequence.Received(1).ConstraintIndexRebuilt(_runId, Arg.Any<IEnumerable<ConstraintName>>(), new ConstraintIndexRebuildOutcome(true, 1));
}
