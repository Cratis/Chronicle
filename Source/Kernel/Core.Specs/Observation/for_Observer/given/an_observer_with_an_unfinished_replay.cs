// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using NSubstitute.Extensions;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// A reactor whose replay up to event 42 stopped early. One event source was handled up to event 20, another was never read.
/// </summary>
public class an_observer_with_an_unfinished_replay : an_observer_ending_a_replay
{
    protected static readonly Key _partlyRead = "partly-read";
    protected static readonly Key _neverRead = "never-read";
    protected static readonly EventSequenceNumber _replayEnd = 42UL;
    protected static readonly EventSequenceNumber _afterReplay = 43UL;

    protected readonly Dictionary<JobId, JobStateWithLastHandledEvent> _storedJobs = [];
    protected readonly List<(JobId Job, ReplayObserverPartitionRequest Request)> _continued = [];
    protected readonly List<StoredHandOver> _writes = [];
    protected bool _jobsCannotBeRead;

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor, EventTypes = [event_type] };
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ContinuedReplays, 1)], 0, 0));
        _storedJobs[_replayJob] = new()
        {
            Id = _replayJob,
            Status = JobStatus.CompletedWithFailures,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Reactor, [event_type]),
            LastHandledEventSequenceNumber = _replayEnd,
            ReplayEndSequenceNumber = _replayEnd,
            IncompletePartitions = [new(_partlyRead, 20UL, 0UL), new(_neverRead, EventSequenceNumber.Unavailable, 0UL)]
        };
        _jobStorage.Configure().Read<JobStateWithLastHandledEvent>(Arg.Any<JobId>()).Returns(call => Task.FromResult(Read(call.Arg<JobId>())));
        _jobStorage.Configure().GetJobs(Arg.Any<JobQuery>())
            .Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(_storedJobs.Values.Cast<JobState>().ToImmutableList())));
        _jobStepStorage.Configure().GetForJob(Arg.Any<JobId>())
            .Returns(_ => Task.FromResult(Catch<IImmutableList<JobStepState>>.Success(ImmutableList<JobStepState>.Empty)));
        _jobsManager.Configure().Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>()).Returns(call =>
        {
            var job = JobId.New();
            var request = call.Arg<ReplayObserverPartitionRequest>();
            _continued.Add((job, request));
            _storedJobs[job] = new()
            {
                Id = job,
                Status = JobStatus.Running,
                Created = DateTimeOffset.UtcNow,
                Request = request,
                StatusChanges = [new() { Status = JobStatus.StartingSteps, Occurred = DateTimeOffset.UtcNow }]
            };
            return Task.FromResult(Result<JobId, StartJobError>.Success(job));
        });
        _faultable.Writing = state => _writes.Add(new(state.NextEventSequenceNumber, [.. state.ReplayingPartitions], [.. state.PartitionClaims ?? []]));
    }

    protected void OnlyUnreadPartition(EventSequenceNumber lastHandled) =>
        _storedJobs[_replayJob].IncompletePartitions = [new(_partlyRead, lastHandled, 0UL)];

    protected Task RunTimers() => _silo.TimerRegistry.FireAllAsync();

    protected async Task EndReplayAndContinue()
    {
        await ReportEndOfReplay();
        await RunTimers();
    }

    /// <summary>
    /// The job that continues a partition ends, and the observer does what follows from it.
    /// </summary>
    /// <param name="lastHandled">The last event the job handled.</param>
    /// <param name="handledAllEvents">Whether the job reached its end.</param>
    /// <param name="replayedEventTypes">The event types the job reports that it replayed.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task LastContinuedReplayEnds(EventSequenceNumber lastHandled, bool handledAllEvents = false, params EventType[] replayedEventTypes)
    {
        var (job, request) = _continued[^1];
        _storedJobs[job].Status = handledAllEvents ? JobStatus.CompletedSuccessfully : JobStatus.CompletedWithFailures;
        _storedJobs[job].HandledAllEvents = handledAllEvents;
        _storedJobs[job].LastHandledEventSequenceNumber = lastHandled;
        await _observer.PartitionReplayed(request.Key, lastHandled, handledAllEvents ? request.ToSequenceNumber : EventSequenceNumber.Unavailable, replayedEventTypes, request.OwnershipEpoch, job);
        await RunTimers();
    }

    Catch<JobStateWithLastHandledEvent, JobError> Read(JobId job)
    {
        if (_jobsCannotBeRead) throw new InvalidOperationException("job storage unavailable");
        return _storedJobs.TryGetValue(job, out var state)
            ? Catch<JobStateWithLastHandledEvent, JobError>.Success(state)
            : Catch<JobStateWithLastHandledEvent, JobError>.Failed(JobError.NotFound);
    }

    protected record StoredHandOver(EventSequenceNumber Next, IReadOnlyList<Key> Replaying, IReadOnlyList<PartitionClaim> Claims);
}
