// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_the_queue_entry_is_missing_after_every_zero_work_lap : given.an_observer_that_rejoined_the_queue_without_moving
{
    async Task Because()
    {
        for (var lap = 0; lap < 5; lap++)
        {
            await ConcludeWithoutMovingWhileOffTheQueue();
        }
    }

    [Fact] async Task should_keep_the_backoff() => (await _observer.IsCatchUpBackedOff()).ShouldBeTrue();
    [Fact] async Task should_not_start_another_catch_up() =>
        await _jobsManager.DidNotReceive().Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
    [Fact] async Task should_keep_the_logical_subscription() => (await _observer.IsSubscribed()).ShouldBeTrue();
}
