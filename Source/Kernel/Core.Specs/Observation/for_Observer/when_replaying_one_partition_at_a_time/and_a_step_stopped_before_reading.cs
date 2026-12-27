// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_one_partition_at_a_time;

/// <summary>
/// The step of one partition finds no subscriber and stops before event 8, without a failure. The step of another partition handles event 9.
/// </summary>
public class and_a_step_stopped_before_reading : given.an_observer_that_runs_its_catch_ups
{
    static readonly EventSequenceNumber _skipped = 8UL;
    static readonly EventSequenceNumber _handled = 9UL;

    readonly JobStateWithLastHandledEvent _progress = new();
    ReplayObserverRequest _replay;
    bool _stoppedWithoutReading;

    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>()).Returns(call =>
        {
            _replay = call.Arg<ReplayObserverRequest>();
            return Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New()));
        });
        _events.Append(_skipped.Value, partition.Value.ToString()!);
        _events.Append(_handled.Value, other_partition.Value.ToString()!);
        ObserverHasMovedTo(10);
        await _observer.Replay();

        var run = new given.a_replay_job_run();
        await run.InitializeAsync();
        var steps = await run.Prepare(_replay, _events);

        // The step asks the observer who is subscribed.
        _observer.SetSubscription(ObserverSubscription.Unsubscribed);
        var stopped = await RunPartitionStep(steps.Single(_ => _.Partition == partition));
        _observer.SetSubscription(subscription);
        _stoppedWithoutReading = _receivedByHealthyClient.Count == 0 && stopped.TryGetError(out _);
        _progress.HandleResult(stopped, new JsonSerializerOptions());
        _progress.HandleResult(await RunPartitionStep(steps.Single(_ => _.Partition == other_partition)), new JsonSerializerOptions());
    }

    async Task Because()
    {
        // What the job of a reactor reports when a step did not complete.
        await _observer.Replayed(_progress.LastHandledEventSequenceNumber);
        await LetTheObserverSettle();
    }

    [Fact] void should_have_stopped_the_step_before_it_read() => _stoppedWithoutReading.ShouldBeTrue();
    [Fact] void should_have_replayed_the_event_of_the_other_partition() => _receivedByHealthyClient.ShouldContain(_handled);
    [Fact] void should_not_have_failed_the_partition() => IsFailed(partition).ShouldBeFalse();
    [Fact] void should_deliver_the_event_the_step_did_not_read() => _receivedByHealthyClient.ShouldContain(_skipped);
}
