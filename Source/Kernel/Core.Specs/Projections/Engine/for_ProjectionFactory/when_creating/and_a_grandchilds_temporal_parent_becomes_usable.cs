// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_a_grandchilds_temporal_parent_becomes_usable : given.a_grandchild_waiting_for_a_usable_temporal_parent
{
    async Task Establish() => await _pipeline.Handle(_reply);

    async Task Because() => await HandleUsableNote();

    [Fact]
    void should_apply_the_reply_once_to_the_note()
    {
        var replies = Children(Notes.Single(note => Equals(note["id"], "note")), "replies");
        replies.Select(reply => ((string?)reply["id"], (long)reply["count"]!)).ShouldContainOnly(("reply", 1L));
        _pending.ShouldBeEmpty();
        ReplyWarnings.ShouldEqual(1);
    }
}
