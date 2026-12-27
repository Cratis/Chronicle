// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_in_one_sweep;

/// <summary>
/// A reactor taking pages is replayed in one sweep. Reading fails after event 1, so the replay never reads event 2.
/// </summary>
public class and_reading_fails_partway : given.an_observer_with_its_jobs
{
    static readonly EventSequenceNumber _read = 1UL;
    static readonly EventSequenceNumber _unread = 2UL;

    readonly List<AppendedEvent> _deliveredByReplay = [];
    readonly List<AppendedEvent> _deliveredAfterwards = [];
    readonly JobStateWithLastHandledEvent _progress = new();
    ObserverSubscription _pageSubscription;
    ReplayObserverRequest _replay;
    CatchUpObserverRequest _catchUp;
    bool _stoppedEarly;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor, EventTypes = [EventType.Unknown] };
        _pageSubscription = subscription with { SubscriberType = typeof(IPartitionPageObserverType) };
        _observer.SetSubscription(_pageSubscription);
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>()).Returns(call =>
        {
            _replay = call.Arg<ReplayObserverRequest>();
            return Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New()));
        });
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            _catchUp = call.Arg<CatchUpObserverRequest>();
            return Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New()));
        });
        _events.Append(_read.Value, partition.Value.ToString()!);
        _events.Append(_unread.Value, other_partition.Value.ToString()!);
        ObserverHasMovedTo(3);
        await _observer.Replay();

        var job = new given.a_one_sweep_replay_job_run();
        await job.InitializeAsync();
        var arguments = await job.Prepare(_replay, _pageSubscription);

        var step = new given.a_page_sweep_step_run();
        await step.InitializeAsync();
        var result = await step.Run(_observer, _pageSubscription, _events, arguments, _deliveredByReplay, failAfterFirstEvent: true);
        _stoppedEarly = result.TryGetError(out _);
        _progress.HandleResult(result, new JsonSerializerOptions());
    }

    async Task Because()
    {
        // What the job of a reactor reports when its step did not complete.
        await _observer.Replayed(_progress.LastHandledEventSequenceNumber);
        await _silo.TimerRegistry.FireAllAsync();
        if (_catchUp is null) return;

        var job = new given.a_one_sweep_catch_up_job_run();
        await job.InitializeAsync();
        var arguments = await job.Prepare(_catchUp, _pageSubscription);

        var step = new given.a_page_sweep_step_run();
        await step.InitializeAsync();
        await step.Run(_observer, _pageSubscription, _events, arguments, _deliveredAfterwards);
    }

    [Fact] void should_have_stopped_the_replay_after_the_first_event() => (_stoppedEarly && _deliveredByReplay.Count == 1).ShouldBeTrue();
    [Fact] void should_have_delivered_the_first_event_as_replayed() => _deliveredByReplay[0].Context.ObservationState.HasFlag(EventObservationState.Replay).ShouldBeTrue();
    [Fact] void should_not_have_failed_any_partition() => (IsFailed(partition) || IsFailed(other_partition)).ShouldBeFalse();
    [Fact] void should_deliver_the_unread_event() => _deliveredAfterwards.Select(_ => _.Context.SequenceNumber).ShouldContain(_unread);
    [Fact] void should_deliver_the_unread_event_as_replayed() => _deliveredAfterwards.Single(_ => _.Context.SequenceNumber == _unread).Context.ObservationState.HasFlag(EventObservationState.Replay).ShouldBeTrue();
}
