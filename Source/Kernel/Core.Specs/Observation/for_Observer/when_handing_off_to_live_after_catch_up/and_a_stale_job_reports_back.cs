// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_a_stale_job_reports_back : given.an_observer_concluding_catch_up_behind_the_tail
{
    EventSequenceNumber _lastHandledBefore;
    EventSequenceNumber _nextBefore;

    async Task Establish()
    {
        _log.Add(EventAt(11));
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(_job));
        await _observer.CatchUp();
        _lastHandledBefore = _stateStorage.State.LastHandledEventSequenceNumber;
        _nextBefore = _stateStorage.State.NextEventSequenceNumber;
    }

    async Task Because()
    {
        await _observer.CaughtUp(JobId.New(), 11UL, 11UL);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_not_deliver_the_replacement_jobs_events() => _delivered.ShouldBeEmpty();
    [Fact] void should_not_apply_the_stale_handled_position() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual(_lastHandledBefore);
    [Fact] void should_not_apply_the_stale_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_nextBefore);
}
