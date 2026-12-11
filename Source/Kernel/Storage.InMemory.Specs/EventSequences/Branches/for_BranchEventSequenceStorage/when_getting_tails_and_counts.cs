// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequenceStorage;

public class when_getting_tails_and_counts : given.a_branch_of_an_event_log
{
    EventSequenceNumber _tail;
    EventSequenceNumber _tailOfAnEventSourceOnlyTheOriginHas;
    EventSequenceNumber _tailOfAnEventSourceTheOriginAddedAfterTheFork;
    EventCount _count;
    bool _hasEventsOnlyTheOriginHas;

    async Task Because()
    {
        _tail = await _branch.GetTailSequenceNumber();
        _tailOfAnEventSourceOnlyTheOriginHas = await _branch.GetTailSequenceNumber(eventSourceId: "b");
        _tailOfAnEventSourceTheOriginAddedAfterTheFork = await _branch.GetTailSequenceNumber(eventSourceId: "z");
        _count = await _branch.GetCount();
        _hasEventsOnlyTheOriginHas = await _branch.HasEventsFor("b");
    }

    [Fact] void should_have_the_branch_s_tail() => _tail.ShouldEqual(new EventSequenceNumber(3));
    [Fact] void should_have_the_origin_s_tail_for_an_event_source_only_the_origin_has() => _tailOfAnEventSourceOnlyTheOriginHas.ShouldEqual(new EventSequenceNumber(ForkPoint));
    [Fact] void should_have_no_tail_for_an_event_source_the_origin_added_after_the_fork() => _tailOfAnEventSourceTheOriginAddedAfterTheFork.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_count_the_origin_up_to_the_fork_and_the_branch() => _count.ShouldEqual(new EventCount(4));
    [Fact] void should_have_events_for_an_event_source_only_the_origin_has() => _hasEventsOnlyTheOriginHas.ShouldBeTrue();
}
