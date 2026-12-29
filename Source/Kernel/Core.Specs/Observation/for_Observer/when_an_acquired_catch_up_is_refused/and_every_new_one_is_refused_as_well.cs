// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_an_acquired_catch_up_is_refused;

public class and_every_new_one_is_refused_as_well : given.an_observer_behind_with_recorded_catch_up_jobs
{
    void Because()
    {
        _turns.Complete(CatchUp());
        for (var index = 0; index < 5 && index < _started.Count; index++) RegisterWithoutItsClaim(index);
    }

    [Fact] void should_stop_starting_jobs() => _started.Count.ShouldEqual(2);
    [Fact] async Task should_back_off() => (await _observer.IsCatchUpBackedOff()).ShouldBeTrue();
    [Fact] async Task should_no_longer_be_preparing() => (await _observer.IsPreparingCatchup()).ShouldBeFalse();
}
