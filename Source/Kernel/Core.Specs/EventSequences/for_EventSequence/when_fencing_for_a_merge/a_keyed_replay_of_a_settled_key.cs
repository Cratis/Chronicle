// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class a_keyed_replay_of_a_settled_key : given.an_event_sequence_with_idempotency_keys
{
    async Task Establish()
    {
        Durable();
        await _eventSequence.FenceForMerge(Guid.NewGuid(), [_eventSourceId]);
    }

    async Task Because() => _result = await AppendKeyed();

    [Fact] void should_return_the_settled_position() => _result.Result.SequenceNumber.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] Task should_not_append_again() => ShouldNotWrite();
}
