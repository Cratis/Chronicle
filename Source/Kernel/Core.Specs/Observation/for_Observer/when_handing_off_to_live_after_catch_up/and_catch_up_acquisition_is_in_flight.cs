// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_catch_up_acquisition_is_in_flight : given.an_observer_concluding_catch_up_behind_the_tail
{
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _start = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _starting = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish()
    {
        _log.Add(EventAt(11));
        var replacement = JobId.New();
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(
            _ =>
            {
                _starting.SetResult();
                return _start.Task;
            },
            _ => Task.FromResult(Result<JobId, StartJobError>.Success(replacement)));
    }

    async Task Because()
    {
        var deadline = TimeSpan.FromSeconds(5);
        var catchUp = _observer.CatchUp();
        await _starting.Task.WaitAsync(deadline, TimeProvider.System);
        var conclusion = Conclude();
        _start.SetResult(Result<JobId, StartJobError>.Success(_job));
        await Task.WhenAll(catchUp, conclusion).WaitAsync(deadline, TimeProvider.System);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_not_deliver_the_gap() => _delivered.ShouldBeEmpty();
    [Fact] async Task should_leave_the_range_to_existing_catch_up() => await _jobsManager.Received().Start<ICatchUpObserver, CatchUpObserverRequest>(
        Arg.Is<CatchUpObserverRequest>(_ => _.FromEventSequenceNumber == _scannedByJob.Next()));
}
