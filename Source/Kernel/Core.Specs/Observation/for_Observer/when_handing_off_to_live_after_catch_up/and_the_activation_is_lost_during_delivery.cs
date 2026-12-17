// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_activation_is_lost_during_delivery : given.an_observer_concluding_catch_up_behind_the_tail
{
    readonly TaskCompletionSource<ObserverSubscriberResult> _stalled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _delivering = new(TaskCreationOptions.RunContinuationsAsynchronously);
    EventSequenceNumber _nextAtLoss;

    void Establish()
    {
        _log.AddRange([EventAt(11, "first"), EventAt(12, "second")]);
        _reactor.OnNext((Key)"second", Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(
            _ =>
            {
                _delivering.SetResult();
                return _stalled.Task;
            },
            call =>
            {
                var events = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _delivered.AddRange(events);
                return Task.FromResult(ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber));
            });
    }

    async Task Because()
    {
        var deadline = TimeSpan.FromSeconds(5);
        await Conclude();
        var abandonedActivation = _observer;
        var oldTimer = _silo.TimerRegistry.FireAllAsync();
        await _delivering.Task.WaitAsync(deadline, TimeProvider.System);
        _nextAtLoss = _stateStorage.State.NextEventSequenceNumber;

        abandonedActivation.Dispose();
        _stalled.SetResult(ObserverSubscriberResult.Ok(12UL));
        await oldTimer.WaitAsync(deadline, TimeProvider.System);
        await Crash();
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _client);

        // Simulate the job's result from its recovered start, then the former live lane retrying the same events.
        _delivered.Add(_log[1]);
        await _observer.PartitionCaughtUp("second", 12UL, 12UL);
        await _observer.Handle("first", [_log[0]]);
        await _observer.Handle("second", [_log[1]]);
    }

    [Fact] void should_persist_the_first_run_before_delivering_the_second() => _nextAtLoss.Value.ShouldEqual(12UL);
    [Fact] async Task should_recover_the_unsettled_run() => await _jobsManager.Received().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
        Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == (Key)"second" && _.FromSequenceNumber == 12UL));
    [Fact] void should_suppress_duplicate_live_delivery() => _delivered.ShouldEqual(_log);
}
