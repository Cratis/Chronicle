// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class when_the_receiver_clock_jumps : given.a_sequence_with_a_merge_fence
{
    readonly Guid _competingToken = Guid.NewGuid();
    IReadOnlyCollection<EventSourceId> _beforeExpiry;
    IReadOnlyCollection<EventSourceId> _atExpiry;

    async Task Because()
    {
        var initialUtc = _clock.Now;
        _clock.Now = initialUtc + TimeSpan.FromHours(1);
        _clock.Advance(TimeSpan.FromMinutes(5) - TimeSpan.FromTicks(1));
        _beforeExpiry = await _eventSequence.FenceForMerge(_competingToken, [_eventSourceId]);
        _clock.Now = initialUtc - TimeSpan.FromHours(1);
        _clock.Advance(TimeSpan.FromTicks(1));
        _atExpiry = await _eventSequence.FenceForMerge(_competingToken, [_eventSourceId]);
    }

    [Fact] void should_stay_fenced_until_the_full_lease_has_elapsed() => _beforeExpiry.ShouldContainOnly(_eventSourceId);
    [Fact] void should_release_the_source_at_the_lease_boundary() => _atExpiry.ShouldBeEmpty();
}
