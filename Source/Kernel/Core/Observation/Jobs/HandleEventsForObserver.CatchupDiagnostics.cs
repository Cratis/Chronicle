// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>
/// Sequence-level diagnostics for an observer-wide catch-up sweep.
/// </content>
public partial class HandleEventsForObserver
{
    static string SequencesOf(AppendedEvent[] events) => string.Join(',', events.Select(@event => @event.Context.SequenceNumber.Value));

    EventSequenceNumber GetReadStartAndLogRange(HandleEventsForObserverState state)
    {
        var from = state.LastSuccessfullyHandledEventSequenceNumber == EventSequenceNumber.Unavailable
            ? state.StartEventSequenceNumber
            : state.LastSuccessfullyHandledEventSequenceNumber.Next();

        // Container logs include Information but not Debug. Only catch-up sweeps report this detail, not replay or live delivery.
        if (_origin != ObservationOrigin.CatchUp) return from;
        try
        {
            logger.CatchUpReadingRange(state.ObserverKey, state.Id.JobId, state.Id.JobStepId, GrainContext?.ActivationId, from, state.EndEventSequenceNumber);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Diagnostics must not interrupt the sweep.
        }

        return from;
    }

    void LogCatchUpReadBatch(HandleEventsForObserverState state, AppendedEvent[] events)
    {
        if (_origin != ObservationOrigin.CatchUp || events.Length == 0) return;
        try
        {
            if (!logger.IsEnabled(LogLevel.Information)) return;
            logger.CatchUpReadBatch(state.ObserverKey, state.Id.JobId, state.Id.JobStepId, GrainContext?.ActivationId, SequencesOf(events));
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Diagnostics must not interrupt the sweep.
        }
    }

    void LogCatchUpPartitionResult(HandleEventsForObserverState state, AppendedEvent[] events, ObserverSubscriberResult result)
    {
        if (_origin != ObservationOrigin.CatchUp) return;
        try
        {
            if (!logger.IsEnabled(LogLevel.Information)) return;

            // Identify the per-partition batch by its sequence numbers rather than logging the partition key or payload.
            logger.CatchUpPartitionAcknowledged(state.ObserverKey, state.Id.JobId, state.Id.JobStepId, GrainContext?.ActivationId, SequencesOf(events), result.State, result.LastSuccessfulObservation);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Diagnostics must not interrupt the sweep.
        }
    }

    void LogCatchUpCheckpoint(HandleEventsForObserverState state, EventSequenceNumber previous, EventSequenceNumber current)
    {
        if (state.EventObservationState.ToObservationOrigin() != ObservationOrigin.CatchUp) return;
        try
        {
            logger.CatchUpCheckpointSaved(state.ObserverKey, state.Id.JobId, state.Id.JobStepId, GrainContext?.ActivationId, previous, current);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Diagnostics must not affect a committed checkpoint.
        }
    }
}
