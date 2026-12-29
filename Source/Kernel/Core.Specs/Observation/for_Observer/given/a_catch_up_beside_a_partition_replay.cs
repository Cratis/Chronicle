// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// A reactor whose user replays one event source. The replay has read event 8, but its job has not reported yet. Event 10 of
/// that source and event 11 of another were missed by live delivery, and the catch-up over all event sources has started.
/// </summary>
public class a_catch_up_beside_a_partition_replay : an_observer_with_its_jobs
{
    protected static readonly EventSequenceNumber _missed = 10UL;
    protected static readonly EventSequenceNumber _missedOfOtherSource = 11UL;

    protected ObserverSubscription _pageSubscription;
    protected CatchUpObserverRequest _catchUp;
    protected JobId _catchUpJob;

    a_partition_replay_job_run _replayJob;
    ReplayObserverPartitionRequest _replay;
    JobStepResult _replayStep;

    protected Task ConcludeReplay() => _replayJob.Conclude(_observer, _replay, _replayStep);

    /// <summary>
    /// Runs the catch-ups of single event sources started since the last call, and reports them the way their jobs do.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task RunAndReportStartedPartitionCatchUps()
    {
        var requests = StartedRequests<CatchUpObserverPartitionRequest>();
        _jobsManager.ClearReceivedCalls();
        foreach (var request in requests)
        {
            var progress = new JobStateWithLastHandledEvent();
            progress.HandleResult(
                await RunPartitionStep(new(request.ObserverKey, request.ObserverType, request.Key, request.FromSequenceNumber, EventSequenceNumber.Max, EventObservationState.None, request.EventTypes)),
                new JsonSerializerOptions());
            await _observer.PartitionCaughtUp(request.Key, progress.LastHandledEventSequenceNumber, progress.LastScannedEventSequenceNumber, request.OwnershipEpoch);
        }
    }

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor, EventTypes = [EventType.Unknown] };
        _pageSubscription = subscription with { SubscriberType = typeof(Jobs.for_HandleEventsForObserver.given.IPartitionPageObserverType) };
        JobId replayJobId = Guid.Parse("55555555-5555-5555-5555-555555555555");
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>()).Returns(call =>
        {
            _replay = call.Arg<ReplayObserverPartitionRequest>();
            return Task.FromResult(Result<JobId, StartJobError>.Success(replayJobId));
        });
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            _catchUp = call.Arg<CatchUpObserverRequest>();
            _catchUpJob = JobId.New();
            return Task.FromResult(Result<JobId, StartJobError>.Success(_catchUpJob));
        });
        _events.Append(8, partition.Value.ToString()!);
        ObserverHasMovedTo(_missed.Value);
        await _observer.ReplayPartition(partition);

        _replayJob = new();
        await _replayJob.InitializeAsync();
        _replayStep = await RunPartitionStep(await _replayJob.Prepare(_replay));
        _events.Append(_missed.Value, partition.Value.ToString()!);
        _events.Append(_missedOfOtherSource.Value, other_partition.Value.ToString()!);
        await _observer.CatchUp();
        _receivedByHealthyClient.Clear();
        _jobsManager.ClearReceivedCalls();
    }
}
