// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

/// <summary>
/// A user replays one event source of a reducer. The step finds no subscriber and stops before reading event 8, and the job
/// reports the replay as over. The read model keeps what it had: what is lost is the rebuild that was asked for, not the data.
/// </summary>
public class and_the_step_of_a_reducer_found_no_subscriber : for_Observer.given.an_observer_with_its_jobs
{
    static readonly EventSequenceNumber _unread = 8UL;
    static readonly EventSequenceNumber _appendedDuringReplay = 10UL;

    for_Observer.given.a_partition_replay_job_run _job;
    ReplayObserverPartitionRequest _request;
    JobStepResult _stopped;
    bool _stoppedWithoutReading;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reducer, EventTypes = [EventType.Unknown] };
        JobId jobId = Guid.Parse("55555555-5555-5555-5555-555555555555");
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>()).Returns(call =>
        {
            _request = call.Arg<ReplayObserverPartitionRequest>();
            return Task.FromResult(Result<JobId, StartJobError>.Success(jobId));
        });
        _events.Append(_unread.Value, partition.Value.ToString()!);
        ObserverHasMovedTo(_appendedDuringReplay.Value);
        await _observer.ReplayPartition(partition);

        _job = new();
        await _job.InitializeAsync();
        var step = await _job.Prepare(_request);

        // The step asks the observer who is subscribed.
        _observer.SetSubscription(ObserverSubscription.Unsubscribed);
        _stopped = await RunPartitionStep(step);
        _observer.SetSubscription(subscription);
        _stoppedWithoutReading = _receivedByHealthyClient.Count == 0 && _stopped.TryGetError(out _);
        _events.Append(_appendedDuringReplay.Value, partition.Value.ToString()!);
    }

    async Task Because()
    {
        _jobsManager.ClearReceivedCalls();
        await _job.Conclude(_observer, _request, _stopped);
        await RunStartedCatchUps();

        // Delivery through another replay of the event source counts as well.
        foreach (var request in StartedRequests<ReplayObserverPartitionRequest>())
        {
            await RunPartitionStep(await _job.Prepare(request));
        }
    }

    [Fact] void should_have_stopped_the_step_before_it_read() => _stoppedWithoutReading.ShouldBeTrue();
    [Fact] void should_not_have_failed_the_partition() => IsFailed(partition).ShouldBeFalse();
    [Fact] void should_deliver_the_event_appended_during_the_replay() => _receivedByHealthyClient.ShouldContain(_appendedDuringReplay);
    [Fact] void should_deliver_the_event_the_step_did_not_read() => _receivedByHealthyClient.ShouldContain(_unread);
}
