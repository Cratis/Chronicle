// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_an_acquired_catch_up_is_refused;

public class and_every_new_one_is_refused_while_the_queue_entry_is_missing : given.an_observer_behind_with_recorded_catch_up_jobs
{
    void Establish() => _appendedEventsQueues.IsSubscribed(_observerKey).Returns(false);

    void Because()
    {
        _turns.Complete(CatchUp());
        for (var index = 0; index < 8 && index < _started.Count; index++) RegisterWithoutItsClaim(index);
    }

    [Fact] void should_only_start_one_more_job_for_the_missing_entry() => _started.Count.ShouldEqual(3);
    [Fact] async Task should_back_off() => (await _observer.IsCatchUpBackedOff()).ShouldBeTrue();
    [Fact] async Task should_no_longer_be_preparing() => (await _observer.IsPreparingCatchup()).ShouldBeFalse();
}
