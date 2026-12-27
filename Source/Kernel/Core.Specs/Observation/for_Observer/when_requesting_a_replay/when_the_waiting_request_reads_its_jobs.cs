// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class when_the_waiting_request_reads_its_jobs : given.an_unsubscribed_projection
{
    readonly JobId _job = JobId.New();
    ulong _epoch;

    async Task Establish()
    {
        await _observer.RequestReplay();
        _epoch = _stateStorage.State.ObserverWideClaim!.Epoch.Value;
    }

    [Fact]
    async Task should_take_over_the_job_seen_only_by_storage()
    {
        StorageSays(JobStatus.Running);

        await Subscribe();

        StartedReplays.ShouldEqual(0);
        _stateStorage.State.ObserverWideClaim!.Job.ShouldEqual(_job);
        await _jobsManager.DidNotReceive().Delete(_job);
    }

    [Fact]
    async Task should_keep_waiting_on_a_failed_storage_read_and_start_when_it_succeeds()
    {
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromResult<Catch<IImmutableList<JobState>>>(new InvalidOperationException()));

        await Subscribe();
        await _observer.RunWatchdogAsync();

        StartedReplays.ShouldEqual(0);
        var snapshot = await _observer.GetInformation();
        ObserverInformationConverters.ToObserverInformation(snapshot.Definition, snapshot.State).IsReplayWaiting.ShouldBeTrue();
        StorageSays(null);
        await _observer.RunWatchdogAsync();
        StartedReplays.ShouldEqual(1);
    }

    [Fact]
    async Task should_wait_for_a_same_epoch_removal_to_finish()
    {
        StorageSays(JobStatus.Removing);

        await Subscribe();
        await _observer.RunWatchdogAsync();

        StartedReplays.ShouldEqual(0);
        _stateStorage.State.ObserverWideClaim!.Job.ShouldEqual(JobId.NotSet);
        StorageSays(null);
        await _observer.RunWatchdogAsync();
        StartedReplays.ShouldEqual(1);
    }

    [Fact]
    async Task should_replace_a_waiting_request_without_starting_a_job()
    {
        StorageSays(JobStatus.Removing);
        await Subscribe();

        var outcome = await _observer.RequestReplay();

        outcome.ShouldEqual(ReplayRequestOutcome.Pending);
        (_stateStorage.State.ObserverWideClaim!.Epoch.Value > _epoch).ShouldBeTrue();
        _stateStorage.State.ObserverWideClaim!.Job.ShouldEqual(JobId.NotSet);
        StartedReplays.ShouldEqual(0);
    }

    [Fact]
    async Task should_not_start_when_the_request_changes_during_the_storage_read()
    {
        var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var listing = new TaskCompletionSource<Catch<IImmutableList<JobState>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ =>
        {
            reading.TrySetResult();
            return listing.Task;
        });
        var bound = TimeSpan.FromSeconds(5);
        var subscribing = Subscribe();
        try
        {
            await reading.Task.WaitAsync(bound);
            (await _observer.RequestReplay().WaitAsync(bound)).ShouldEqual(ReplayRequestOutcome.Pending);
        }
        finally
        {
            listing.TrySetResult(Catch<IImmutableList<JobState>>.Success(ImmutableList<JobState>.Empty));
            await subscribing.WaitAsync(bound);
        }

        StartedReplays.ShouldEqual(0);
        (_stateStorage.State.ObserverWideClaim!.Epoch.Value > _epoch).ShouldBeTrue();
        _stateStorage.State.ObserverWideClaim!.Job.ShouldEqual(JobId.NotSet);
    }

    void StorageSays(JobStatus? status)
    {
        IImmutableList<JobState> jobs = status is { } value
            ? ImmutableList.Create(new JobState
            {
                Id = _job,
                Status = value,
                Created = DateTimeOffset.UtcNow,
                Progress = new() { TotalSteps = 2 },
                Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown]) { OwnershipEpoch = _epoch }
            })
            : ImmutableList<JobState>.Empty;
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromResult(Catch<IImmutableList<JobState>>.Success(jobs)));
    }
}
