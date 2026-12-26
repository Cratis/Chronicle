// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_lookup_of_missed_events_fails;

/// <summary>
/// The watchdog finds the missed event while a conclusion is going to route the observer, and leaves it to that. The
/// conclusion then fails to save the state and never routes.
/// </summary>
public class and_another_catch_up_conclusion_fails_while_it_is_repeated : given.a_healthy_event_appended_before_observing_subscribes
{
    readonly given.blockable_observer_state_write _write = new();
    readonly given.grain_turns _turns = new();
    readonly TaskCompletionSource<Result<EventSequenceNumber, GetSequenceNumberError>> _lookup = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly SaveFailed _failure = new();
    Exception _error;
    int _lookups;
    int _lookupsWhileHeld;
    bool _savingWhenAnswered;
    int _startedBeforeTick;

    public and_another_catch_up_conclusion_fails_while_it_is_repeated() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _write : null!;

    void Establish() => _failingLookups = 1;

    async Task Because()
    {
        await ConcludeFirstCatchUp();
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>()).Returns(_ =>
            ++_lookups == 1 ? _lookup.Task : Task.FromResult(Result<EventSequenceNumber, GetSequenceNumberError>.Success(3UL)));

        var tick = _turns.Call(_observer.RunWatchdogAsync);
        _turns.RunUntilIdle();
        _lookupsWhileHeld = _lookups;
        _write.Block = true;
        var concluding = _turns.Call(() => _observer.CaughtUp(JobId.New(), EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable));
        _turns.RunUntilIdle();
        _savingWhenAnswered = _write.Writing.Task.IsCompleted;
        _lookup.SetResult(Result<EventSequenceNumber, GetSequenceNumberError>.Success(3UL));
        _turns.RunUntilIdle();
        _write.Block = false;
        _write.Release.SetException(_failure);
        try
        {
            _turns.Complete(concluding, tick);
        }
        catch (Exception exception)
        {
            _error = exception;
        }

        _startedBeforeTick = _started.Count;
        _turns.Complete(_turns.Call(_observer.RunWatchdogAsync));
    }

    [Fact] void should_have_been_looking_when_the_other_concluded() => _lookupsWhileHeld.ShouldEqual(1);
    [Fact] void should_have_been_saving_when_the_lookup_answered() => _savingWhenAnswered.ShouldBeTrue();
    [Fact] void should_report_the_failure_to_save() => _error.ShouldEqual(_failure);
    [Fact] void should_have_left_it_to_the_conclusion() => _startedBeforeTick.ShouldEqual(1);
    [Fact] void should_catch_up_on_the_next_tick() => _started.Count.ShouldEqual(2);

    sealed class SaveFailed() : Exception("The state could not be saved.");
}
