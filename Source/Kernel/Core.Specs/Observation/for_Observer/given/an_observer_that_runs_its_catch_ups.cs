// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// An observer whose catch-ups are prepared by the real job and run one step at a time.
/// </summary>
public class an_observer_that_runs_its_catch_ups : an_observer_with_its_jobs
{
    readonly Queue<(JobId Id, CatchUpObserverRequest Request)> _started = new();
    JobId _job;
    JobStateWithLastHandledEvent _progress;
    HandleEventsForPartitionArguments[] _steps;

    protected int TimesReceived(EventSequenceNumber sequenceNumber) => _receivedByHealthyClient.Count(_ => _ == sequenceNumber);

    protected Task Conclude() => _observer.CaughtUp(_job, _progress.LastHandledEventSequenceNumber, _progress.LastScannedEventSequenceNumber);

    protected async Task PrepareStartedCatchUp()
    {
        (_job, var request) = _started.Dequeue();
        _progress = new();
        var run = new a_catch_up_job_run();
        await run.InitializeAsync();
        _steps = await run.Prepare(_observer, _job, request, _events);
    }

    protected async Task RunStepOf(Key key) =>
        _progress.HandleResult(await RunPartitionStep(_steps.Single(_ => _.Partition == key)), new JsonSerializerOptions());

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

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [EventType.Unknown] };
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            var id = JobId.New();
            _started.Enqueue((id, call.Arg<CatchUpObserverRequest>()));
            return Task.FromResult(Result<JobId, StartJobError>.Success(id));
        });
    }
}
