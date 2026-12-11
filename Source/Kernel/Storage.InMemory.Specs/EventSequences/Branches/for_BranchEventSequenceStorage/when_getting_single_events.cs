// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequenceStorage;

public class when_getting_single_events : given.a_branch_of_an_event_log
{
    AppendedEvent _atTheForkPoint;
    AppendedEvent _afterTheForkPoint;
    Option<AppendedEvent> _lastOfAnEventSourceOnlyTheOriginHas;
    Option<AppendedEvent> _lastOfAnEventSourceTheOriginAddedAfterTheFork;

    async Task Because()
    {
        _atTheForkPoint = await _branch.GetEventAt(ForkPoint);
        _afterTheForkPoint = await _branch.GetEventAt(ForkPoint + 1);
        _lastOfAnEventSourceOnlyTheOriginHas = await _branch.TryGetLastInstanceOfAny("b", [_placed.Id]);
        _lastOfAnEventSourceTheOriginAddedAfterTheFork = await _branch.TryGetLastInstanceOfAny("z", [_placed.Id]);
    }

    [Fact] void should_get_the_origin_s_event_up_to_the_fork_point() => Describe(_atTheForkPoint).ShouldEqual("1: b");
    [Fact] void should_get_the_branch_s_event_after_the_fork_point() => Describe(_afterTheForkPoint).ShouldEqual("2: a");
    [Fact] void should_find_the_last_event_of_an_event_source_in_the_origin() => _lastOfAnEventSourceOnlyTheOriginHas.TryGetValue(out _).ShouldBeTrue();
    [Fact] void should_not_find_an_event_the_origin_appended_after_the_fork() => _lastOfAnEventSourceTheOriginAddedAfterTheFork.TryGetValue(out _).ShouldBeFalse();
}
