// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Represents a <see cref="JobState"/> that knows about the last handled event.
/// </summary>
public class JobStateWithLastHandledEvent : JobState
{
    /// <summary>
    /// Gets or sets the event sequence number of the last handled event.
    /// </summary>
    public EventSequenceNumber LastHandledEventSequenceNumber { get; set; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets or sets the event sequence number of the last event a completed step read, whether it was handled or
    /// excluded by the observer's filters.
    /// </summary>
    /// <remarks>
    /// Only steps that completed contribute, so this never runs ahead of an event a step left unhandled. It can be
    /// ahead of <see cref="LastHandledEventSequenceNumber"/> when the trailing events were excluded by filters.
    /// </remarks>
    public EventSequenceNumber LastScannedEventSequenceNumber { get; set; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets or sets the value indicating whether the step completed without leaving events behind.
    /// </summary>
    /// <remarks>
    /// This is true both when every event was handled and when the step succeeded having read no events at
    /// all — on its own it says nothing about whether any work was done. Use
    /// <see cref="SucceededWithoutHandlingAnyEvents"/> to tell the two apart.
    /// </remarks>
    public bool HandledAllEvents { get; set; }

    /// <summary>
    /// Gets or sets the partition replay step's proof that every delivery was acknowledged without resuming from a checkpoint.
    /// </summary>
    public bool AllReadEventsAcknowledged { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the partition replay step replaced the stored read model with a rebuilt one.
    /// </summary>
    public bool ReadModelReplaced { get; set; }

    /// <summary>
    /// Gets or sets the event types read by the partition replay step.
    /// </summary>
    public IEnumerable<EventType> EventTypesRead { get; set; } = [];

    /// <summary>
    /// Gets or sets the observer filters the partition replay step applied. They are empty when it applied none; null means
    /// it was not recorded, which proves nothing.
    /// </summary>
    public ObserverDurableSubscriptionFilters? FiltersApplied { get; set; }

    /// <summary>
    /// Gets or sets the per-partition replay steps and their successfully handled watermarks.
    /// </summary>
    public IList<ReplayPartitionStep> ReplayPartitionSteps { get; set; } = [];

    /// <summary>
    /// Gets or sets the partitions left incomplete by catch-up or a replay. Null means no list was written, as with older jobs.
    /// </summary>
    public IList<IncompletePartition>? IncompletePartitions { get; set; }

    /// <summary>
    /// Gets or sets whether catch-up or a replay left too many incomplete partitions to store individually and must restart.
    /// </summary>
    public bool IncompletePartitionsOverflowed { get; set; }

    /// <summary>
    /// Gets or sets the last event the replay was to hand out as replayed, for every partition alike. Everything after it is new.
    /// Unavailable means it was not recorded, as with older jobs.
    /// </summary>
    public EventSequenceNumber ReplayEndSequenceNumber { get; set; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets or sets a value indicating whether the replay walks the whole sequence in one step instead of one step per partition.
    /// </summary>
    public bool ReplayedInOneSweep { get; set; }

    /// <summary>
    /// Gets or sets the failed partition keys captured before the replay began.
    /// </summary>
    public IList<Key> FailedPartitionKeys { get; set; } = [];

    /// <summary>
    /// Gets or sets the instant before replay steps were prepared. Failures recorded later cannot be resolved by this replay.
    /// </summary>
    public DateTimeOffset ReplayStartedAt { get; set; } = DateTimeOffset.MinValue;

    /// <summary>
    /// Gets a value indicating whether the step completed successfully without handling a single event.
    /// </summary>
    /// <remarks>
    /// "Successfully did nothing" is not "handled everything". Treating the two as the same lets a caller
    /// conclude work was done when the step never reached a subscriber.
    /// </remarks>
    public bool SucceededWithoutHandlingAnyEvents => HandledAllEvents && !LastHandledEventSequenceNumber.IsActualValue;

    /// <summary>
    /// Gets or sets a value indicating whether a projection partition replay cleared its sink ledger before dispatch.
    /// </summary>
    public bool ReplayPartitionLedgerCleared { get; set; }

    /// <summary>
    /// The <see cref="ObserverKey"/>.
    /// </summary>
    public IObserverJobRequest ObserverRequest => (IObserverJobRequest)Request;

    /// <summary>
    /// The <see cref="ObserverDetails"/>.
    /// </summary>
    public ObserverDetails ObserverDetails => new(ObserverRequest.ObserverKey, ObserverRequest.ObserverType);

    /// <summary>
    /// Handles state based on <see cref="JobStepResult"/>.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <param name="jsonSerializerOptions">The serializer options used to deserialize the result.</param>
    public void HandleResult(JobStepResult result, JsonSerializerOptions jsonSerializerOptions)
    {
        var isFullResult = !result.TryGetError(out _);
        var handleEventsResult = HandleEventsStepResults.ReadProgress(result, jsonSerializerOptions);

        if (isFullResult && handleEventsResult is not null)
        {
            RecordScanned(handleEventsResult.LastScannedEventSequenceNumber);
        }

        // A step can report success without a readable result — there is nothing to record when the step
        // did not come back with one.
        if (handleEventsResult is null)
        {
            return;
        }

        // Completion is the step's own status, independent of whether the handled watermark moves: a resumed step
        // that finds everything left excluded by filters completes with the watermark it already had.
        if (isFullResult)
        {
            HandledAllEvents = true;
        }

        if (IsNewerThanRecorded(handleEventsResult.LastHandledEventSequenceNumber))
        {
            LastHandledEventSequenceNumber = handleEventsResult.LastHandledEventSequenceNumber;
        }
    }

    /// <summary>
    /// Record how far a completed step read, keeping the furthest any step reached.
    /// </summary>
    /// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> the step read up to.</param>
    void RecordScanned(EventSequenceNumber sequenceNumber)
    {
        if (sequenceNumber.IsActualValue &&
            (!LastScannedEventSequenceNumber.IsActualValue || sequenceNumber > LastScannedEventSequenceNumber))
        {
            LastScannedEventSequenceNumber = sequenceNumber;
        }
    }

    /// <summary>
    /// Check whether a sequence number reported by a step moves the recorded one forward.
    /// </summary>
    /// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> the step reported.</param>
    /// <returns>True when it should be recorded, false when the recorded one already says more.</returns>
    /// <remarks>
    /// <see cref="EventSequenceNumber.Unavailable"/> is the largest possible value, so a step that handled
    /// nothing would compare as newer than one that handled events and overwrite it. A step only moves the
    /// recorded number forward with an actual value.
    /// </remarks>
    bool IsNewerThanRecorded(EventSequenceNumber sequenceNumber)
    {
        if (!LastHandledEventSequenceNumber.IsActualValue)
        {
            return true;
        }

        return sequenceNumber.IsActualValue && sequenceNumber > LastHandledEventSequenceNumber;
    }
}
