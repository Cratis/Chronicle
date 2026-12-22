// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class renewing_a_lapsed_merge_fence : given.a_sequence_with_a_merge_fence
{
    IReadOnlyCollection<EventSourceId> _held;

    async Task Because()
    {
        _clock.Advance(TimeSpan.FromMinutes(5));
        _batchResult = await _eventSequence.AppendMergeBatch(_token, [], [], CorrelationId.New(), [], Identity.System, _batchScopes);
        _held = await _eventSequence.FenceForMerge(Guid.NewGuid(), [_eventSourceId]);
    }

    [Fact] void should_refuse_renewal() => _batchResult.Result.Errors.ShouldContainOnly(AppendError.MergeFenceLost);
    [Fact] void should_leave_the_source_available_to_another_merge() => _held.ShouldBeEmpty();
    [Fact] void should_write_no_events() => _writes.ShouldEqual(0);
}
