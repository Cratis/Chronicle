// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;
using HandledBatch = Cratis.Monads.Catch<(Cratis.Chronicle.Observation.ObserverSubscriberResult Result, Cratis.Chronicle.Concepts.Events.AppendedEvent[] HandledEvents), OneOf.Types.None>;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>
/// Partial for rebuilding the read model of a reducer partition from its first event.
/// </content>
public partial class HandleEventsForPartition
{
    const int MaxRebuildAttempts = 3;

    static bool IsReplayingAsAWhole(ObserverState state) =>
        state.IsReplaying || state.RunningState == ObserverRunningState.Replaying;

    static bool AsksForRebuild(HandleEventsForPartitionState currentState) =>
        currentState.ReplayEpoch is not null && (currentState.RebuildsReadModel || IsRetryOfReplay(currentState));

    /// <summary>
    /// Gets whether the step retries a replay from its first event. A retry is delivered as live, so only the epoch tells.
    /// </summary>
    /// <param name="currentState">The state of the step.</param>
    /// <returns>True if it does.</returns>
    static bool IsRetryOfReplay(HandleEventsForPartitionState currentState) =>
        currentState.EventObservationState == EventObservationState.None && CoversEveryEvent(currentState);

    static bool CoversEveryEvent(HandleEventsForPartitionState currentState) =>
        currentState.StartEventSequenceNumber == EventSequenceNumber.First &&
        currentState.EndEventSequenceNumber == EventSequenceNumber.Max;

    static DeliveryPlan InRebuild(DeliveryPlan plan, PartitionRebuild? rebuild, EventSequenceNumber? commitAt = null) =>
        rebuild is null
            ? plan
            : plan with { Context = plan.Context with { Rebuild = new(rebuild.Position) { CommitAt = commitAt } } };

    static bool IsObsolete(HandleEventsForPartitionState currentState, ObserverState observerState) =>
        ObserverJobScope.IsObsolete(
            new ReplayObserverPartitionRequest(
                currentState.ObserverKey,
                ObserverType.Reducer,
                currentState.Partition,
                currentState.StartEventSequenceNumber,
                currentState.EndEventSequenceNumber,
                currentState.EventTypes)
            {
                OwnershipEpoch = currentState.OwnershipEpoch
            },
            observerState);

    static string StoppedRebuilding(PartitionRebuildAnswer answer) => $"The subscriber stopped rebuilding the read model ({answer})";

    static BatchOutcome FailRebuild(PerformProgress progress, params string[] messages)
    {
        // The rebuild is gone, so the partition fails at the start of the range and not at the event that failed.
        progress.LastAttempted = EventSequenceNumber.Unavailable;
        return BatchOutcome.Fail(new(messages, string.Empty, FailureKind.Unknown));
    }

    async Task<PartitionRebuild?> StartRebuild(HandleEventsForPartitionState currentState, ObserverSubscription subscription, EventType[] eventTypesToRead)
    {
        if (!AsksForRebuild(currentState) || !subscription.SubscriberType.IsAssignableTo(typeof(IReducerObserverSubscriber)))
        {
            return null;
        }

        var eligibility = await PartitionRebuildEligibility.For(currentState.ObserverKey, storage, clusterReleases);
        var reason = eligibility.Reason ?? await ReasonNotToRebuild(currentState, eligibility, eventTypesToRead);
        if (reason is not null)
        {
            logger.ReadModelNotCorrected(currentState.Partition, reason);
            return null;
        }

        return new(eligibility.Sink!);
    }

    async Task<string?> ReasonNotToRebuild(HandleEventsForPartitionState currentState, PartitionRebuildEligibility eligibility, EventType[] eventTypesToRead)
    {
        if (!CoversEveryEvent(currentState))
        {
            return "the replay does not cover every event of the partition";
        }

        // A replay stored before the upgrade can still be limited to some of the event types.
        if (eligibility.Reducer.EventTypes.Any(reduced => !eventTypesToRead.Any(read => read.Id == reduced.EventType.Id)))
        {
            return "the replay does not read every event type of the reducer";
        }

        return IsReplayingAsAWhole(await _observer.GetState()) ? "the whole observer is replaying" : null;
    }

    async Task<JobStepResult> DeliverRange(
        HandleEventsForPartitionState currentState,
        ObserverSubscription subscription,
        PerformProgress progress,
        CancellationToken cancellationToken)
    {
        // A failure while deciding must not be recorded at the checkpoint, since a later start can not rebuild.
        var checkpoint = progress.LastHandled;
        if (AsksForRebuild(currentState)) progress.LastHandled = EventSequenceNumber.Unavailable;
        var rebuild = await StartRebuild(currentState, subscription, _generationPins);
        if (rebuild is null) progress.LastHandled = checkpoint;
        progress.Rebuild = rebuild;

        var rangeStart = rebuild is not null || currentState.LastSuccessfullyHandledEventSequenceNumber == EventSequenceNumber.Unavailable
            ? currentState.StartEventSequenceNumber
            : currentState.LastSuccessfullyHandledEventSequenceNumber.Next();
        DeliveryPlan? plan = null;
        while (true)
        {
            if (plan is null && rebuild is not null)
            {
                // Read before the cursor opens: everything up to this position is then part of what the cursor reads.
                rebuild.StartOver(await GetEventSequenceStorage(
                    currentState.ObserverKey.EventStore,
                    currentState.ObserverKey.Namespace,
                    currentState.ObserverKey.EventSequenceId).GetTailSequenceNumber());
                progress.LastScanned = EventSequenceNumber.Unavailable;
                progress.AllReadEventsAcknowledged = true;
            }

            var start = plan is not null && progress.LastScanned.IsActualValue ? progress.LastScanned.Next() : rangeStart;
            using var events = await OpenEventCursor(currentState, subscription, start, plan is not null, cancellationToken);
            if (plan is null && rebuild is null && ShouldCaptureRetryPosition(currentState, subscription))
            {
                try
                {
                    if (!await CaptureRetryPosition(currentState, subscription, cancellationToken))
                    {
                        return ClosedResult(progress.LastHandled);
                    }
                }
                catch (Exception error) when (!cancellationToken.IsCancellationRequested)
                {
                    progress.LastAttempted = currentState.StartEventSequenceNumber;
                    return await FailBatch(currentState, progress, FailureOf(error));
                }
            }

            plan = plan is { } previous
                ? previous with { Events = events, NonRedactionEventTypeIds = GetNonRedactionEventTypeIds() }
                : await CreateDeliveryPlan(currentState, subscription, events, cancellationToken);
            var outcome = await DeliverBatches(plan, progress, cancellationToken);

            // Reopen with the grown type list, retaining the plan and any rebuild in progress.
            if (!outcome.TryGetValue(out var result)) continue;
            if (rebuild is not { MustStartOver: true }) return result;
            plan = null;
        }
    }

    async Task<BatchOutcome> ApplyRebuildResult(DeliveryPlan plan, PerformProgress progress, PartitionRebuild rebuild, HandledBatch batch, AppendedEvent[]? slice, CancellationToken cancellationToken)
    {
        if (batch.TryGetException(out var exception))
        {
            progress.LastAttempted = EventSequenceNumber.Unavailable;
            return BatchOutcome.Fail(FailureOf(exception));
        }

        if (!batch.TryGetResult(out var answer)) return BatchOutcome.Continue;

        var (result, events) = answer;
        if (result.State != ObserverSubscriberState.Ok) return await StopRebuild(plan, progress, result);

        switch (result.Rebuild)
        {
            case PartitionRebuildAnswer.Folded:
                RecordSuccessfulObservation(plan.State);
                if (!AcknowledgesAll(result, events)) progress.AllReadEventsAcknowledged = false;
                rebuild.Folded(events);
                return BatchOutcome.Continue;

            case PartitionRebuildAnswer.SessionLost:
                return StartOverOrFail(progress, rebuild);

            case PartitionRebuildAnswer.NotConfirmed when !rebuild.IsConfirmed:
                // An older subscriber already folded the batch onto the stored read model, so go on as it expects.
                logger.ReadModelNotCorrected(plan.State.Partition, "the silo handling the events does not support it");
                progress.Rebuild = null;
                return await ApplyBatchResult(plan, progress, batch, slice, cancellationToken);

            default:
                return FailRebuild(progress, StoppedRebuilding(result.Rebuild));
        }
    }

    async Task<BatchOutcome> StopRebuild(DeliveryPlan plan, PerformProgress progress, ObserverSubscriberResult result)
    {
        progress.LastAttempted = EventSequenceNumber.Unavailable;
        if (result.State == ObserverSubscriberState.Disconnected)
        {
            logger.EventHandlerDisconnected(plan.State.Partition, progress.LastHandled);
            return BatchOutcome.Fail(new([SubscriberDisconnected], string.Empty, FailureKind.Disconnected));
        }

        if (result is { State: ObserverSubscriberState.Deferred, Deferral: { } deferral })
        {
            // What was folded is gone when the partition resumes, so it has to resume from the start.
            deferral = deferral with { ResumeFrom = plan.State.StartEventSequenceNumber };
            await ReportPartitionDeferred(plan.State, deferral);
            return BatchOutcome.Stop(JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(CreateResult(progress.LastHandled) with { Deferral = deferral })));
        }

        if (result.State is not (ObserverSubscriberState.Failed or ObserverSubscriberState.Deferred))
        {
            result = FailedByUnknownAnswer(plan, result);
        }

        logger.FailedHandlingEvents(plan.State.Partition, EventCount.Zero, plan.State.StartEventSequenceNumber, progress.LastHandled);
        return BatchOutcome.Fail(new([.. result.ExceptionMessages], result.ExceptionStackTrace, FailureKind.Handling, result.FailurePolicy, result.WebhookGone));
    }

    BatchOutcome StartOverOrFail(PerformProgress progress, PartitionRebuild rebuild)
    {
        if (!rebuild.TryRequestStartOver())
        {
            return FailRebuild(progress, $"The rebuilt read model was lost {MaxRebuildAttempts} times before it was stored");
        }

        return BatchOutcome.Stop(ClosedResult(progress.LastHandled));
    }

    /// <summary>
    /// Stores the rebuilt read model, or removes the stored one when no event was left to fold.
    /// </summary>
    /// <param name="plan">The <see cref="DeliveryPlan"/>.</param>
    /// <param name="progress">The progress of the step.</param>
    /// <param name="rebuild">The rebuild to finish.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The outcome.</returns>
    async Task<BatchOutcome> FinishRebuild(DeliveryPlan plan, PerformProgress progress, PartitionRebuild rebuild, CancellationToken cancellationToken)
    {
        // No silo may write an older version of the read model after it is replaced.
        await observerServiceClient.SettleWritesFor(new(plan.State.ObserverKey, ObserverType.Reducer), plan.State.Partition);

        var observerState = await _observer.GetState();
        if (cancellationToken.IsCancellationRequested || IsObsolete(plan.State, observerState) || await IsClosedForResume(plan.State))
        {
            return BatchOutcome.Stop(ClosedResult(progress.LastHandled));
        }

        if (IsReplayingAsAWhole(observerState))
        {
            return FailRebuild(progress, "A replay of the whole observer started before the rebuilt read model was stored");
        }

        var bound = rebuild.BoundFor(progress.LastScanned);
        return rebuild.LastFolded is { } last
            ? await CommitRebuild(plan, progress, rebuild, last, bound, cancellationToken)
            : await RemoveReadModel(plan, progress, rebuild.Sink, bound);
    }

    async Task<BatchOutcome> CommitRebuild(DeliveryPlan plan, PerformProgress progress, PartitionRebuild rebuild, AppendedEvent last, EventSequenceNumber bound, CancellationToken cancellationToken)
    {
        // The last event is only sent to carry the request: a subscriber that holds the rebuild does not fold it again.
        var batch = await HandleBatch(InRebuild(plan, rebuild, bound), [last], cancellationToken);
        if (batch.TryGetException(out var exception))
        {
            progress.LastAttempted = EventSequenceNumber.Unavailable;
            return BatchOutcome.Fail(FailureOf(exception));
        }

        if (!batch.TryGetResult(out var answer)) return FailRebuild(progress, "The rebuilt read model was not stored");
        if (answer.Result.State != ObserverSubscriberState.Ok) return await StopRebuild(plan, progress, answer.Result);
        if (answer.Result.Rebuild == PartitionRebuildAnswer.SessionLost) return StartOverOrFail(progress, rebuild);
        if (answer.Result.Rebuild != PartitionRebuildAnswer.Committed)
        {
            // An older subscriber took over and folded the last event onto the stored read model, so it is wrong until a retry rebuilds it.
            return FailRebuild(progress, StoppedRebuilding(answer.Result.Rebuild));
        }

        var handled = last.Context.SequenceNumber;
        if (!await ReportFromWork(handled)) return BatchOutcome.Stop(ClosedResult(progress.LastHandled));
        progress.LastHandled = handled;
        await ReportHandledEvents(plan.State.Partition, rebuild.Counts, handled, cancellationToken);
        progress.ReadModelReplaced = true;
        return BatchOutcome.Continue;
    }

    async Task<BatchOutcome> RemoveReadModel(DeliveryPlan plan, PerformProgress progress, ISink sink, EventSequenceNumber bound)
    {
        var partition = plan.State.Partition;
        var position = await sink.GetLastHandledPosition(partition);
        if (await sink.ReplaceIsolated(partition, null, bound) == IsolatedReplaceResult.Superseded)
        {
            return FailRebuild(progress, "The stored read model covers later events than the replay");
        }

        progress.ReadModelReplaced = true;
        if (position.Outcome != LastHandledPositionOutcome.NoRow) await NotifyRemoved(plan.State.ObserverKey, partition, bound);
        return BatchOutcome.Continue;
    }

    async Task NotifyRemoved(ObserverKey observerKey, Key partition, EventSequenceNumber bound)
    {
        try
        {
            var notifier = _grainFactory.GetGrain<IProjectionChangesetNotifier>(new ProjectionChangesetNotifierKey(observerKey.ObserverId, observerKey.EventStore, observerKey.Namespace));
            await notifier.Notify(observerKey.Namespace, partition.ToString(), [], new(ReadModelChangeType.Removed, bound, _clock.GetUtcNow(), CorrelationId.NotSet));
        }
        catch (Exception exception)
        {
            // The read model is gone already, and running the step again would not tell the watchers either.
            logger.FailedNotifyingRemovedReadModel(exception, partition);
        }
    }

    /// <summary>
    /// Represents a rebuild of the read model as the step follows it. The subscriber holds the read model itself.
    /// </summary>
    /// <param name="sink">The sink holding the stored read model.</param>
    sealed class PartitionRebuild(ISink sink)
    {
        readonly Dictionary<EventTypeId, EventCount> _counts = [];
        EventSequenceNumber _tail = EventSequenceNumber.Unavailable;
        int _lost;

        public ISink Sink { get; } = sink;

        /// <summary>
        /// Gets the last event folded. It is kept because the commit has to deliver it again.
        /// </summary>
        public AppendedEvent? LastFolded { get; private set; }

        public EventSequenceNumber Position => LastFolded?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable;

        public bool IsConfirmed { get; private set; }

        public bool MustStartOver { get; private set; }

        public IReadOnlyDictionary<EventTypeId, EventCount> Counts => _counts;

        public void StartOver(EventSequenceNumber tail)
        {
            _tail = tail;
            _counts.Clear();
            LastFolded = null;
            MustStartOver = false;
        }

        public void Folded(AppendedEvent[] events)
        {
            IsConfirmed = true;
            LastFolded = events[^1];
            foreach (var (eventType, count) in events.CountByEventType())
            {
                _counts[eventType] = _counts.GetValueOrDefault(eventType, EventCount.Zero) + count;
            }
        }

        public bool TryRequestStartOver() => MustStartOver = ++_lost < MaxRebuildAttempts;

        /// <summary>
        /// Gets the last position the rebuilt read model covers.
        /// </summary>
        /// <param name="lastScanned">The last event the step read.</param>
        /// <returns>The position. Never unavailable, since that would replace a read model of any age.</returns>
        public EventSequenceNumber BoundFor(EventSequenceNumber lastScanned)
        {
            var tail = _tail.IsActualValue ? _tail : EventSequenceNumber.First;
            return lastScanned.IsActualValue && lastScanned > tail ? lastScanned : tail;
        }
    }
}
