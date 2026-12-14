// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_live_delivery_admission;

public class when_the_only_place_is_held_by_a_delivery_awaiting_another_observer : given.three_blocked_observers
{
    protected override int Limit => 1;

    readonly TaskCompletionSource _bothSpilled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _caughtUp;
    int _startedBeforeRelease;

    void Establish()
    {
        // The delivery that holds the only place completes only once another observer has caught up, as a reactor that
        // awaits the completion of work it triggered in another observer does. Without a spill the other observer is
        // never reached, because it is waiting for the place the first one holds.
        foreach (var observer in _observers)
        {
            observer.CatchUp().Returns(_ =>
            {
                // The holder keeps its place until both observers without one have been sent to catch-up.
                if (Interlocked.Increment(ref _caughtUp) == 2)
                {
                    _bothSpilled.TrySetResult();
                    foreach (var release in _releases) release.TrySetResult();
                }

                return Task.CompletedTask;
            });
        }
    }

    async Task Because()
    {
        await _queue.Enqueue([_event]);
        StartWorkers();
        _startedBeforeRelease = _delivered.Reader.Count;
        await _bothSpilled.Task.WaitAsync(CompletionTimeout, TimeProvider.System);
    }

    [Fact] void should_deliver_live_only_to_the_holder_of_the_place() => _startedBeforeRelease.ShouldEqual(1);
    [Fact] void should_let_the_others_catch_up_instead_of_waiting() => _caughtUp.ShouldEqual(2);
    [Fact] void should_never_deliver_to_more_than_one_at_once() => _peakDeliveries.ShouldEqual(1);
    [Fact] void should_tell_each_observer_without_a_place_what_it_will_not_receive_live() => _observers.Skip(1).ShouldEachConformTo(observer => observer.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IObserver.LiveDeliveriesDiscarded)));
}
