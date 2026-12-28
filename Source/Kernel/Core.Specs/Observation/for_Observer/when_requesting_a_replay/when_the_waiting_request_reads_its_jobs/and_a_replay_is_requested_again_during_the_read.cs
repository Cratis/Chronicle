// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay.when_the_waiting_request_reads_its_jobs;

public class and_a_replay_is_requested_again_during_the_read : given.a_waiting_request
{
    static readonly TimeSpan _bound = TimeSpan.FromSeconds(5);
    readonly TaskCompletionSource _reading = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<Catch<IImmutableList<JobState>>> _listing = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ReplayRequestOutcome _outcome;

    void Establish() => _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ =>
    {
        _reading.TrySetResult();
        return _listing.Task;
    });

    async Task Because()
    {
        var subscribing = Subscribe();
        try
        {
            await _reading.Task.WaitAsync(_bound, TimeProvider.System);
            _outcome = await _observer.RequestReplay().WaitAsync(_bound, TimeProvider.System);
        }
        finally
        {
            _listing.TrySetResult(Catch<IImmutableList<JobState>>.Success(ImmutableList<JobState>.Empty));
            await subscribing.WaitAsync(_bound, TimeProvider.System);
        }
    }

    [Fact] void should_answer_that_the_replay_is_pending() => _outcome.ShouldEqual(ReplayRequestOutcome.Pending);
    [Fact] void should_not_start_a_replay() => StartedReplays.ShouldEqual(0);
    [Fact] void should_keep_the_newer_request() => (_stateStorage.State.ObserverWideClaim!.Epoch.Value > _epoch).ShouldBeTrue();
    [Fact] void should_not_record_a_job() => _stateStorage.State.ObserverWideClaim!.Job.ShouldEqual(JobId.NotSet);
}
