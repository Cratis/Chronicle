// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Jobs;
using Microsoft.Extensions.Logging;
namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Represents a job for retrying a failed partition.
/// </summary>
/// /// <param name="jsonSerializerOptions">The serializer options used for JSON serialization.</param>
/// <param name="logger">The logger.</param>
public class CatchUpObserverPartition(
    JsonSerializerOptions jsonSerializerOptions,
    ILogger<CatchUpObserverPartition> logger) : Job<CatchUpObserverPartitionRequest, JobStateWithLastHandledEvent>, ICatchUpObserverPartition
{
    /// <inheritdoc/>
    protected override Task OnFailedToPrepare()
    {
        JobFailures.FailedToPrepare(ServiceProvider, "catch_up_partition");
        return base.OnFailedToPrepare();
    }

    /// <inheritdoc/>
    protected override async Task OnAllStepsCompleted()
    {
        JobFailures.Completed(ServiceProvider, "catch_up_partition", State.Progress);
        using var scope = logger.BeginJobScope(JobId, JobKey);
        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);
        if (State is { HandledAllEvents: false, LastHandledEventSequenceNumber.IsActualValue: true })
        {
            logger.NotAllEventsWereHandled(nameof(CatchUpObserverPartition), State.LastHandledEventSequenceNumber);
        }

        // A step that completed having read only events the observer's filters exclude handled nothing, yet the
        // partition is caught up all the same and must stop holding back live delivery.
        var lastScanned = State.HandledAllEvents ? State.LastScannedEventSequenceNumber : EventSequenceNumber.Unavailable;
        if (!State.LastHandledEventSequenceNumber.IsActualValue && !lastScanned.IsActualValue)
        {
            logger.NoEventsWereHandled(nameof(CatchUpObserverPartition));
            if (!State.HandledAllEvents) return;

            // There was nothing to read, so the partition is caught up to where the job started. Without this report its
            // hold and claim have no owner left, and the healthy partition ends up quarantined.
            lastScanned = PositionBeforeStart();
        }

        await observer.PartitionCaughtUp(Request, Request.Key, State.LastHandledEventSequenceNumber, lastScanned);
    }

    /// <inheritdoc/>
    protected override Task OnStepCompletedOrStopped(JobStepId jobStepId, JobStepResult result)
    {
        State.HandleResult(result, jsonSerializerOptions);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    protected override Task<IImmutableList<JobStepDetails>> PrepareSteps(CatchUpObserverPartitionRequest request)
    {
        var steps = new[]
        {
            CreateStep<IHandleEventsForPartition>(
                new HandleEventsForPartitionArguments(
                    request.ObserverKey,
                    request.ObserverType,
                    request.Key,
                    request.FromSequenceNumber,
                    EventSequenceNumber.Max,
                    EventObservationState.None,
                    request.EventTypes)
                {
                    ReaderScope = request.ReaderScope
                })
        }.ToImmutableList();

        return Task.FromResult<IImmutableList<JobStepDetails>>(steps);
    }

    EventSequenceNumber PositionBeforeStart() =>
        Request.FromSequenceNumber.IsActualValue && Request.FromSequenceNumber > EventSequenceNumber.First
            ? Request.FromSequenceNumber - 1UL
            : EventSequenceNumber.Unavailable;
}
