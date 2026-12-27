// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned;

public class and_a_quarantined_observer_finds_storage_wiped : given.a_new_client_observer
{
    int _savesAfterWipe;
    bool _loggedBeforeAnyNewSave;

    async Task Establish()
    {
        await Subscribe();
        await _observer.TransitionTo<QuarantinedObserver>();
        (await _observer.IsObserverQuarantined()).ShouldBeTrue();
        await _snapshots.ClearStateAsync();
        _eventSequence.GetTailSequenceNumber().Returns(Task.FromResult<EventSequenceNumber>(100UL));
        _snapshots.BeforeWrite = () =>
        {
            if (_savesAfterWipe++ == 0) _loggedBeforeAnyNewSave = FirstPositions.Any();
            return Task.CompletedTask;
        };
    }

    async Task Because()
    {
        await Subscribe();
        await Subscribe();
    }

    [Fact] void should_report_the_saved_position_once() => FirstPositions.Single()["StartPosition"].ShouldEqual(EventSequenceNumber.First.Value);
    [Fact] void should_not_emit_before_a_save() => _loggedBeforeAnyNewSave.ShouldBeFalse();
    [Fact] void should_only_count_once() => _measurements.SumOf(Counter).ShouldEqual(1);
}
