// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequences.when_reading_the_event_log_of_a_rehearsal;

/// <summary>
/// The rehearsal appended its first event when production's tail was 2, numbered right after it, and then copied
/// production's next event.
/// </summary>
public class and_it_has_events_of_its_own : given.production_and_a_rehearsal
{
    IReadOnlyList<AppendedEvent> _events;

    async Task Establish()
    {
        await _productionLog.AppendMany([Event(3, "d")]);
        await _own.AppendMany(
        [
            Event(3, "a", BranchProvenance.ForWatermark(2UL, DateTimeOffset.UnixEpoch)),
            Event(4, "d", BranchProvenance.ForMirror(3UL, DateTimeOffset.UnixEpoch))
        ]);
    }

    async Task Because() => _events = await ReadAll(await _eventLog.GetFromSequenceNumber(EventSequenceNumber.First));

    [Fact] void should_read_production_up_to_its_first_event_and_then_its_own() => _events.Select(Describe).ShouldEqualInOrder(["0: a", "1: b", "2: c", "3: a", "4: d"]);
    [Fact] void should_read_production_s_events_as_copies_at_their_own_numbers() =>
        _events.Take(3).Select(_ => BranchProvenance.MirroredFrom(_.Context.Causation)!.Value).ShouldEqualInOrder([0UL, 1UL, 2UL]);
    [Fact] void should_read_its_own_event_as_its_own() => BranchProvenance.IsMirrored(_events[3].Context.Causation).ShouldBeFalse();
}
