// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.while_the_observer_catches_up;

/// <summary>
/// Under steady appends every conclusion is followed by another observer-wide catch-up. The partition must not wait for that one too.
/// </summary>
public class and_events_keep_the_observer_catching_up : given.a_partition_with_its_own_catch_up
{
    bool _heldAfterItsReport;

    async Task Establish()
    {
        await StartObserverCatchUp(walkingEveryPartition: true);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<Concepts.Events.EventSequenceNumber>(), Arg.Any<IEnumerable<Concepts.Events.EventType>>())
            .Returns(call => call.Arg<Concepts.Events.EventSequenceNumber>());
        _eventSequence.GetTailSequenceNumber().Returns(500UL);
    }

    async Task Because()
    {
        await ReportThePartition();
        _heldAfterItsReport = IsHeld;
        await ConcludeObserverCatchUp();
    }

    [Fact] void should_keep_the_hold_while_the_catch_up_runs() => _heldAfterItsReport.ShouldBeTrue();
    [Fact] void should_release_the_partition_at_the_first_conclusion() => IsHeld.ShouldBeFalse();
}
