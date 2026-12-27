// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_one_partition_at_a_time.given;

/// <summary>
/// A catch-up with a step for each of two partitions. The first partition's step is done when an event is appended to each of
/// them, and the queue delivers neither. The second partition's step then runs.
/// </summary>
public class an_observer_with_a_step_that_finished_early : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    protected static readonly EventSequenceNumber _undelivered = 10UL;
    protected static readonly EventSequenceNumber _lastEvent = 12UL;

    readonly Queue<(JobId Id, CatchUpObserverRequest Request)> _started = new();
    JobId _job;
    JobStateWithLastHandledEvent _progress;
    HandleEventsForPartitionArguments[] _steps;

    protected int TimesReceived(EventSequenceNumber sequenceNumber) => _receivedByHealthyClient.Count(_ => _ == sequenceNumber);

    protected Task ReportUndeliveredAsDiscarded() =>
        _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery(partition, _undelivered, _undelivered)]);

    protected Task RunTheOtherStep() => RunStepOf(other_partition);

    protected Task Conclude() => _observer.CaughtUp(_job, _progress.LastHandledEventSequenceNumber, _progress.LastScannedEventSequenceNumber);

    /// <summary>
    /// Runs what the observer has scheduled and every catch-up it starts, until it starts none.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task LetTheObserverSettle()
    {
        for (var lap = 0; lap < 5; lap++)
        {
            await _silo.TimerRegistry.FireAllAsync();
            if (_started.Count == 0) return;
            await PrepareStartedCatchUp();
            foreach (var step in _steps) await RunStepOf(step.Partition);
            await Conclude();
        }
    }

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [EventType.Unknown] };
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            var id = JobId.New();
            _started.Enqueue((id, call.Arg<CatchUpObserverRequest>()));
            return Task.FromResult(Result<JobId, StartJobError>.Success(id));
        });

        _events.Append(8, other_partition.Value.ToString()!);
        _events.Append(9, partition.Value.ToString()!);
        ObserverHasMovedTo(8);
        await _observer.CatchUp();
        await PrepareStartedCatchUp();
        await RunStepOf(partition);

        _events.Append(_undelivered.Value, partition.Value.ToString()!);
        _events.Append(_lastEvent.Value, other_partition.Value.ToString()!);
    }

    async Task PrepareStartedCatchUp()
    {
        (_job, var request) = _started.Dequeue();
        _progress = new();
        var run = new Cratis.Chronicle.Observation.for_Observer.given.a_catch_up_job_run();
        await run.InitializeAsync();
        _steps = await run.Prepare(_observer, _job, request, _events);
    }

    async Task RunStepOf(Key key) =>
        _progress.HandleResult(await RunPartitionStep(_steps.Single(_ => _.Partition == key)), new JsonSerializerOptions());
}
