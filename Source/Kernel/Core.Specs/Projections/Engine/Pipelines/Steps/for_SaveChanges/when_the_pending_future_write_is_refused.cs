// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges;

public class when_the_pending_future_write_is_refused : given.a_pending_future_save
{
    SinkEvent _event;

    void Establish()
    {
        _event = Substitute.For<SinkEvent>((Key)_context.Event.Context.EventSourceId, _context.EventSequenceNumber);
        _context = _context with { SinkEvent = _event };
        _context.AddPendingFutureSave("later-root", _futureChangeset);
        _writingSink.ApplyChangesFor(_event, _futureKey, _futureChangeset, _context.EventSequenceNumber, SinkWriteMode.Always, immediately: true)
            .Returns(SinkWriteResult.Refused([]));
    }

    async Task Because() => _result = await _step.Perform(_projection, _context);

    [Fact] void should_leave_the_waiting_change_unresolved() => _futures.DidNotReceive().ResolveFuture(_futureId);
    [Fact] void should_not_write_any_later_waiting_change() =>
        _writingSink.DidNotReceive().ApplyChangesFor(Arg.Any<SinkEvent>(), (Key)"later-root", Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>(), Arg.Any<bool>());
}
