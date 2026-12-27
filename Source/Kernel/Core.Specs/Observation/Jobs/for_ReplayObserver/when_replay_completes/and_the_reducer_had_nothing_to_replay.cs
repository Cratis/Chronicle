// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

/// <summary>
/// The job has no steps, so nothing opens the replay on the silos before the job completes.
/// </summary>
public class and_the_reducer_had_nothing_to_replay : given.a_replay_observer_job
{
    readonly List<string> _calls = [];
    IJobsManager _jobsManager;

    protected override void ConfigureSilo()
    {
        var jobsStorage = Substitute.For<Cratis.Choreography.Storage.IJobsStorage>();
        jobsStorage.GetFor(Arg.Any<string>(), Arg.Any<string>()).Returns(new Cratis.Choreography.Storage.JobsStorage(_jobStorage, _jobStepStorage));
        _silo.AddService(jobsStorage);
    }

    void Establish()
    {
        _observer.GetFailedPartitionKeys().Returns([]);
        _jobsManager = Substitute.For<IJobsManager>();
        _jobsManager.GetAllJobs().Returns(Task.FromResult<IImmutableList<JobState>>([]));
        _silo.AddProbe(_ => _jobsManager);
        _replayServiceClient.BeginReplayFor(Arg.Any<ObserverDetails>()).Returns(_ =>
        {
            _calls.Add(nameof(IObserverServiceClient.BeginReplayFor));
            return Task.CompletedTask;
        });

        // A silo only finds a replay to end when it was begun.
        _replayServiceClient.EndReplayFor(Arg.Any<ObserverDetails>()).Returns(_ =>
        {
            var begun = _calls.Contains(nameof(IObserverServiceClient.BeginReplayFor));
            _calls.Add(nameof(IObserverServiceClient.EndReplayFor));
            return begun
                ? Task.CompletedTask
                : Task.FromException(new ReplayFinalizationFailed(ICanHandleReplayForObserver.Error.CouldNotGetReplayContext));
        });
        _job.NotificationRetryDelay = TimeSpan.Zero;
        _job.PrepareSynchronouslyForTesting = true;
    }

    async Task Because()
    {
        await _job.Start(_request with { ObserverType = ObserverType.Reducer });
        await _job.CompletionNotification;
    }

    [Fact] void should_begin_the_replay_and_put_the_empty_read_model_in_place() => string.Join(',', _calls).ShouldEqual("BeginReplayFor,EndReplayFor");
    [Fact] async Task should_let_the_observer_continue_from_the_first_event() => await _observer.Received(1).Replayed(EventSequenceNumber.Unavailable, Arg.Any<ulong?>(), Arg.Any<JobId>());
}
