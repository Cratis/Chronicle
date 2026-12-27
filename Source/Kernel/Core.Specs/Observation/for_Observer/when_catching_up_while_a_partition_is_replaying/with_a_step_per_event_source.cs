// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_while_a_partition_is_replaying;

/// <summary>
/// A user replays one event source of a reactor. Events 10 and 11 are missed by live delivery, and the catch-up over all
/// event sources starts while that replay is not finished.
/// </summary>
public class with_a_step_per_event_source : given.an_observer_with_its_jobs
{
    static readonly EventSequenceNumber _replayed = 8UL;
    static readonly EventSequenceNumber _missed = 10UL;
    static readonly EventSequenceNumber _missedOfOtherSource = 11UL;

    given.a_partition_replay_job_run _replayJob;
    ReplayObserverPartitionRequest _replay;
    JobStepResult _replayStep;
    CatchUpObserverRequest _catchUp;
    JobId _catchUpJob;
    EventSequenceNumber[] _deliveredByCatchUp;
    bool _replayHeldDuringCatchUp;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor, EventTypes = [EventType.Unknown] };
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
        _events.Append(_replayed.Value, partition.Value.ToString()!);
        ObserverHasMovedTo(_missed.Value);
        await _observer.ReplayPartition(partition);

        _replayJob = new();
        await _replayJob.InitializeAsync();

        // The step has read what there was, but its job has not concluded, so the replay is still held.
        _replayStep = await RunPartitionStep(await _replayJob.Prepare(_replay));
        _receivedByHealthyClient.Clear();
        _events.Append(_missed.Value, partition.Value.ToString()!);
        _events.Append(_missedOfOtherSource.Value, other_partition.Value.ToString()!);
    }

    async Task Because()
    {
        await _observer.CatchUp();
        _replayHeldDuringCatchUp = (await _observer.GetState()).ReplayingPartitions.Contains(partition);

        var job = new given.a_catch_up_job_run();
        await job.InitializeAsync();
        job.AskForFailedPartitions(_observer);
        var progress = new JobStateWithLastHandledEvent();
        foreach (var step in await job.Prepare(_observer, _catchUpJob, _catchUp, _events))
        {
            progress.HandleResult(await RunPartitionStep(step), new JsonSerializerOptions());
        }

        await _observer.CaughtUp(_catchUpJob, progress.LastHandledEventSequenceNumber, progress.LastScannedEventSequenceNumber);
        _deliveredByCatchUp = [.. _receivedByHealthyClient];

        _jobsManager.ClearReceivedCalls();
        await _replayJob.Conclude(_observer, _replay, _replayStep);
        await RunStartedCatchUps();
    }

    [Fact] void should_still_be_replaying_when_catching_up() => _replayHeldDuringCatchUp.ShouldBeTrue();
    [Fact] void should_deliver_the_other_event_source() => _deliveredByCatchUp.ShouldContain(_missedOfOtherSource);
    [Fact] void should_not_have_failed_any_partition() => (IsFailed(partition) || IsFailed(other_partition)).ShouldBeFalse();
    [Fact] void should_not_deliver_the_replaying_event_source() => _deliveredByCatchUp.ShouldNotContain(_missed);
    [Fact] void should_deliver_the_missed_event_only_once_in_total() => _receivedByHealthyClient.Count(_ => _ == _missed).ShouldEqual(1);
}
