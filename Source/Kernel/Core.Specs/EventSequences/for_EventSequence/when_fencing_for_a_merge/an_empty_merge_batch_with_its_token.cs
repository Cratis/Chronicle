// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class an_empty_merge_batch_with_its_token : given.a_sequence_with_a_merge_fence
{
    IReadOnlyCollection<EventSourceId> _held;

    protected override EventSequenceId SequenceId => "orders";

    async Task Because()
    {
        _clock.Advance(TimeSpan.FromMinutes(4));
        _batchResult = await _eventSequence.AppendMergeBatch(_token, [], [], CorrelationId.New(), [], Identity.System, _batchScopes);
        _clock.Advance(TimeSpan.FromMinutes(1));
        _held = await _eventSequence.FenceForMerge(Guid.NewGuid(), [_eventSourceId]);
    }

    [Fact] void should_succeed() => _batchResult.IsSuccess.ShouldBeTrue();
    [Fact] void should_hold_the_fence_past_its_original_expiry() => _held.ShouldContainOnly(_eventSourceId);
    [Fact] void should_write_no_events() => _writes.ShouldEqual(0);
    [Fact] Task should_not_ensure_storage_indexes() => _eventSequenceStorage.DidNotReceive().EnsureIndexes();
}
