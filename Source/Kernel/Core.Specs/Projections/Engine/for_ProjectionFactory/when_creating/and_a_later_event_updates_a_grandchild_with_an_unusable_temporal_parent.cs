// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_a_later_event_updates_a_grandchild_with_an_unusable_temporal_parent : given.a_grandchild_waiting_for_a_usable_temporal_parent
{
    async Task Establish()
    {
        await _pipeline.Handle(_reply);
        var sequenceNumber = _reply.Context.SequenceNumber;
        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(true);
        cursor.Current.Returns([_reply]);
        _eventSequenceStorage.GetHeadSequenceNumber(
            Arg.Is<IEnumerable<EventType>>(types => types.Any(type => type.Id == _replyAdded.Id)),
            _reply.Context.EventSourceId).Returns(sequenceNumber);
        _eventSequenceStorage.GetRange(sequenceNumber, sequenceNumber, _reply.Context.EventSourceId, Arg.Any<IEnumerable<EventType>>()).Returns(cursor);
    }

    async Task Because() => await HandleNoteChangedForReply();

    [Fact]
    void should_apply_the_later_event_and_leave_nothing_queued()
    {
        var replies = Children(Notes.Single(note => Equals(note["id"], "note")), "replies");
        replies.Select(reply => ((string?)reply["id"], (string?)reply["text"])).ShouldContainOnly(("reply", "changed"));
        _pending.ShouldBeEmpty();
    }
}
