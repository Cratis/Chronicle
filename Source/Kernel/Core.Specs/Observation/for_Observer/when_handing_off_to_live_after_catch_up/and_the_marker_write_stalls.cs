// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_marker_write_stalls : given.an_observer_concluding_catch_up_behind_the_tail
{
    readonly for_Observer.given.blockable_observer_state_write _write = new();
    EventSequenceNumber _nextWhileBlocked;
    bool _newSnapshotCompleted;
    CatchUpObserverRequest? _recovery;

    public and_the_marker_write_stalls() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _write : null!;

    void Establish()
    {
        _log.Add(EventAt(11));
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            _recovery = call.Arg<CatchUpObserverRequest>();
            return Result<JobId, StartJobError>.Success(JobId.New());
        });
    }

    async Task Because()
    {
        var limit = TimeSpan.FromSeconds(5);
        await Conclude();
        _write.Block = true;
        var timer = _silo.TimerRegistry.FireAllAsync();
        try
        {
            await _write.Writing.Task.WaitAsync(limit, TimeProvider.System);
            var writesBeforeTimeout = _write.Completed;
            var waitingForHandoff = _observer.GetState();
            _clock.Advance(TimeSpan.FromSeconds(10));
            await timer.WaitAsync(limit, TimeProvider.System);
            _nextWhileBlocked = (await waitingForHandoff.WaitAsync(limit, TimeProvider.System)).NextEventSequenceNumber;

            // Only the handoff's completion can release this call; its own clock has not advanced again.
            await _observer.GetState().WaitAsync(limit, TimeProvider.System);
            await _observer.CatchUp().WaitAsync(limit, TimeProvider.System);
            _newSnapshotCompleted = _write.Completed != writesBeforeTimeout || _recovery is not null;
        }
        finally
        {
            _write.Block = false;
            _write.Release.SetResult();
        }

        var retryStarted = Stopwatch.GetTimestamp();
        while (_recovery is null && Stopwatch.GetElapsedTime(retryStarted) < limit)
        {
            await _silo.TimerRegistry.FireAllAsync().WaitAsync(limit, TimeProvider.System);
            if (_recovery is null) await Task.Delay(TimeSpan.FromMilliseconds(10), TimeProvider.System);
        }
    }

    [Fact] void should_release_the_waiter_at_the_gap() => _nextWhileBlocked.Value.ShouldEqual(11UL);
    [Fact] void should_not_dispatch_an_event_without_a_durable_marker() => _delivered.ShouldBeEmpty();
    [Fact] void should_not_race_the_old_write_with_a_new_snapshot() => _newSnapshotCompleted.ShouldBeFalse();
    [Fact] void should_route_recovery_from_the_gap_when_storage_resumes() => _recovery!.FromEventSequenceNumber.Value.ShouldEqual(11UL);
}
