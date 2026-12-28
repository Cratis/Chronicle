// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_the_observer_is_subscribed_anew_while_the_backoff_is_kept : given.an_observer_that_rejoined_the_queue_without_moving
{
    async Task Establish()
    {
        await ConcludeWithoutMovingWhileOffTheQueue();
        await _observer.Unsubscribe();
        await _observer.Subscribe<IObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero);
        _jobsManager.ClearReceivedCalls();
    }

    Task Because() => ConcludeWithoutMovingWhileOffTheQueue();

    [Fact] void should_rejoin_the_physical_queue() => _queued.ShouldBeTrue();
    [Fact] async Task should_start_exactly_one_catch_up() =>
        await _jobsManager.Received(1).Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
}
