// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_a_grandchilds_temporal_parent_stays_unusable : given.a_grandchild_waiting_for_a_usable_temporal_parent
{
    async Task Because() => await _pipeline.Handle(_reply);

    [Fact]
    void should_keep_the_reply_queued_without_writing_a_note()
    {
        _pending.Select(future => future.Event.Context.SequenceNumber).ShouldContainOnly(_reply.Context.SequenceNumber);
        Notes.ShouldBeEmpty();
        ReplyWarnings.ShouldEqual(1);
    }
}
