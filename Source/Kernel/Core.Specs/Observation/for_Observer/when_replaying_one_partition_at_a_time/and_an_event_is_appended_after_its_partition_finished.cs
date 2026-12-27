// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_one_partition_at_a_time;

/// <summary>
/// The observer has left the live queue while it replays, so nobody hands it the events that are appended meanwhile.
/// </summary>
public class and_an_event_is_appended_after_its_partition_finished : given.an_observer_that_runs_its_catch_ups
{
    static readonly EventSequenceNumber _appendedToTheFinishedPartition = 10UL;
    static readonly EventSequenceNumber _lastEvent = 12UL;

    readonly JobStateWithLastHandledEvent _progress = new();
    ReplayObserverRequest _replay;
    HandleEventsForPartitionArguments[] _steps;

    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>()).Returns(call =>
        {
            _replay = call.Arg<ReplayObserverRequest>();
            return Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New()));
        });
        _events.Append(8, other_partition.Value.ToString()!);
        _events.Append(9, partition.Value.ToString()!);
        ObserverHasMovedTo(10);
        await _observer.Replay();

        var run = new given.a_replay_job_run();
        await run.InitializeAsync();
        _steps = await run.Prepare(_replay, _events);
        await RunReplayStepOf(partition);

        _events.Append(_appendedToTheFinishedPartition.Value, partition.Value.ToString()!);
        _events.Append(_lastEvent.Value, other_partition.Value.ToString()!);
        await RunReplayStepOf(other_partition);
    }

    async Task Because()
    {
        await _observer.Replayed(_progress.LastHandledEventSequenceNumber);
        await LetTheObserverSettle();
    }

    [Fact] void should_deliver_the_event_once() => TimesReceived(_appendedToTheFinishedPartition).ShouldEqual(1);
    [Fact] void should_deliver_the_last_event_once() => TimesReceived(_lastEvent).ShouldEqual(1);
    [Fact] void should_mark_the_events_that_were_there_before_the_replay_as_replayed() => ReceivedAsReplayed().ShouldContainOnly([(EventSequenceNumber)8UL, (EventSequenceNumber)9UL]);
    [Fact] void should_move_past_the_last_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)13UL);

    EventSequenceNumber[] ReceivedAsReplayed() =>
    [
        .. _subscriber.ReceivedCalls()
            .SelectMany(call => call.GetArguments().OfType<IEnumerable<AppendedEvent>>())
            .SelectMany(events => events)
            .Where(@event => @event.Context.ObservationState.HasFlag(EventObservationState.Replay))
            .Select(@event => @event.Context.SequenceNumber)
    ];

    async Task RunReplayStepOf(Concepts.Keys.Key key) =>
        _progress.HandleResult(await RunPartitionStep(_steps.Single(_ => _.Partition == key)), new JsonSerializerOptions());
}
