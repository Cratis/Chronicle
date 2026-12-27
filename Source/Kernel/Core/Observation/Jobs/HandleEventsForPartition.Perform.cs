// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using HandledBatch = Cratis.Monads.Catch<(Cratis.Chronicle.Observation.ObserverSubscriberResult Result, Cratis.Chronicle.Concepts.Events.AppendedEvent[] HandledEvents), OneOf.Types.None>;

namespace Cratis.Chronicle.Observation.Jobs;

public partial class HandleEventsForPartition
{
    static EventSequenceNumber GetLastScanned(EventSequenceNumber lastScanned, BoundedEventCursor events)
    {
        foreach (var @event in events.Current)
        {
            if (!lastScanned.IsActualValue || @event.Context.SequenceNumber > lastScanned)
            {
                lastScanned = @event.Context.SequenceNumber;
            }
        }

        return lastScanned;
    }

    static EventSequenceNumber NextFailedAt(HandleEventsForPartitionState currentState, EventSequenceNumber lastHandled) =>
        lastHandled.IsActualValue ? lastHandled.Next() : currentState.StartEventSequenceNumber;

    static BatchFailure FailureOf(Exception exception)
    {
        var failure = new BatchFailure(exception.GetAllMessages().ToArray(), exception.StackTrace ?? string.Empty, exception.ToFailureKind());
        return failure.Kind == FailureKind.Timeout
            ? failure with { Messages = SubscriberTimeoutIdentity.IncludeIn(exception, [TransientTimeouts.ShortMessageFor(exception)]), StackTrace = string.Empty }
            : failure;
    }

    static bool AcknowledgesAll(ObserverSubscriberResult result, AppendedEvent[] events) =>
        result.State == ObserverSubscriberState.Ok &&
        events.Length != 0 &&
        result.LastSuccessfulObservation.IsActualValue &&
        result.LastSuccessfulObservation >= events[^1].Context.SequenceNumber;

    async Task<Catch<JobStepResult>> PerformPreparedStep(HandleEventsForPartitionState currentState, CancellationToken cancellationToken)
    {
        var progress = new PerformProgress
        {
            AllReadEventsAcknowledged = !currentState.LastSuccessfullyHandledEventSequenceNumber.IsActualValue
        };
        var subscription = await _observer.GetSubscription();
        _generationDelivery = subscription.GenerationDelivery;

        // A step is prepared, and its grain activated, when its job starts, but a job keeps only a window of its steps
        // running, so a step can start long after. The client that was subscribed when it was prepared may be gone by
        // then, and delivering through its connection would find nobody. This runs on the step's background task, which
        // has no access to the grain's own services, hence the factory kept from when the step was prepared or activated.
        if (subscription.IsSubscribed)
        {
            RefreshSubscriber(subscription, currentState.Partition);
        }

        try
        {
            progress.LastHandled = currentState.LastSuccessfullyHandledEventSequenceNumber;
            if (_subscriber is null || !subscription.IsSubscribed)
            {
                logger.PerformingStoppedUnsubscribed(currentState.Partition);
                return JobStepResult.Failed(SubscriberDisconnected, "This should have been ensured in the Prepare operation");
            }
            if (cancellationToken.IsCancellationRequested)
            {
                logger.CancelledBeforeHandlingAnyEvents(currentState.Partition);
                return JobStepResult.Failed(PerformJobStepError.CancelledWithNoResult());
            }

            if (_subscriber is not IWebhookObserverSubscriber) await ResolveSubscriberSubject(currentState.ObserverKey);
            await ResolveEventTypesToRead(currentState, subscription, progress);
            return await DeliverRange(currentState, subscription, progress, cancellationToken);
        }
        catch (TaskCanceledException)
        {
            return CancelledResult(currentState.Partition, progress.LastHandled);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return CancelledResult(currentState.Partition, progress.LastHandled);
        }
        catch (Exception e) when (TransientTimeouts.IsTimeout(e))
        {
            return TimedOutResult(currentState, progress.LastHandled, e, progress.AttemptedFailure);
        }
        catch (Exception e)
        {
            return await FailedUnexpectedlyResult(currentState, progress.LastHandled, e, progress.AttemptedFailure);
        }
    }

    void RefreshSubscriber(ObserverSubscription subscription, Key partition)
    {
        var subscriberKey = GetObserverSubscriberKey(subscription, partition);
        if (_subscriberKey is not null && _subscriberKey != subscriberKey)
        {
            _subscriber = _grainFactory.GetGrain(subscription.SubscriberType, subscriberKey) as IObserverSubscriber;
        }

        _subscriberKey = subscriberKey;
        _isCollapsingProjection = subscription.IsCollapsingProjection;
    }

    /// <summary>
    /// Points the step at the activation that live delivery uses for a collapsing projection.
    /// </summary>
    /// <param name="partition">The <see cref="Key">partition</see> the step handles.</param>
    /// <param name="cancellationToken">The token that tells the step to stop. The observer is not asked once that has happened.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The projection relies on a single activation, whose key holds the address of the subscription, and that address can change
    /// while the step is running. Only the address is taken: the step keeps the event types, filters and subscriber it started with.
    /// It also keeps the address it has when the observer has no subscription or does not answer, because not knowing about a newer
    /// address is no reason to stop, let alone to fail the partition.
    /// </remarks>
    async Task FollowCollapsingProjection(Key partition, CancellationToken cancellationToken)
    {
        if (!_isCollapsingProjection || cancellationToken.IsCancellationRequested) return;
        try
        {
            var subscription = await _observer.GetSubscription();
            if (subscription.IsSubscribed && subscription.IsCollapsingProjection)
            {
                RefreshSubscriber(_deliverySubscription with { SiloAddress = subscription.SiloAddress }, partition);
            }
        }
        catch (Exception error)
        {
            logger.KeepingAddressOfCollapsingProjection(error, partition);
        }
    }

    async Task ResolveEventTypesToRead(HandleEventsForPartitionState currentState, ObserverSubscription subscription, PerformProgress progress)
    {
        var scopedEventTypes = ObserverReaderScope
            .ForRequest(currentState.ReaderScope, currentState.EventTypes)
            .EventTypesToRead(currentState.EventTypes);
        progress.IsWildcard = scopedEventTypes is null && subscription.EventTypes.Count == 0;

        // A wildcard subscription has no fixed list, so resolve its current set from the observer.
        _generationPins = scopedEventTypes?.ToArray() ?? (progress.IsWildcard
            ? (await _observer.GetEventTypes()).ToArray()
            : subscription.EventTypes.ToArray());
        _generationEventStore = currentState.ObserverKey.EventStore;
        _eventTypes = storage.GetEventStore(currentState.ObserverKey.EventStore).EventTypes;
        await RefreshEventTypeSchemas(_eventTypes);
    }

    async Task RefreshEventTypeSchemas(IEventTypesStorage eventTypes) =>
        _eventTypeSchemas = (await eventTypes.GetFor(_generationPins)).ToDictionary(_ => _.Type);

    async Task<bool> TryExpandEventTypesToRead(PerformProgress progress)
    {
        var eventTypes = _eventTypes!;
        var latest = await eventTypes.GetLatestForAllEventTypes();
        if (ReferenceEquals(latest, progress.LastComparedEventTypes)) return false;
        progress.LastComparedEventTypes = latest;

        var pinnedIds = _generationPins.Select(type => type.Id).ToHashSet();
        var added = latest.Select(schema => schema.Type).Where(type => !pinnedIds.Contains(type.Id)).ToArray();
        if (added.Length == 0) return false;

        _generationPins = [.. _generationPins, .. added];
        await RefreshEventTypeSchemas(eventTypes);
        return true;
    }

    HashSet<EventTypeId> GetNonRedactionEventTypeIds() => _generationPins
        .Where(type => type.Id != GlobalEventTypes.Redaction)
        .Select(type => type.Id)
        .ToHashSet();

    async Task<BoundedEventCursor> OpenEventCursor(
        HandleEventsForPartitionState currentState,
        ObserverSubscription subscription,
        EventSequenceNumber start,
        bool reopening,
        CancellationToken cancellationToken)
    {
        // A storage batch can hold thousands of events; a client or webhook subscriber gets them a bounded call
        // at a time, so its timeout guards a known amount of work and every answered call is checkpointed.
        var maxEventsPerCall = await configurationProvider.GetMaxEventsPerSubscriberCallForObserver(currentState.ObserverKey, subscription.SubscriberType);
        var storageEvents = Storage.EventSequences.BoundedEventCursor.Over(
            await OpenDurableRange(currentState, subscription, start, reopening, cancellationToken),
            maxEventsPerCall);
        var maximumEventsPerCall = _subscriber is IUnpartitionedObserverSubscriber
            ? Math.Min(MaxEventsPerBatch, ObserverSubscriberExtensions.MaximumEventsPerUnpartitionedCall)
            : MaxEventsPerBatch;
        return new BoundedEventCursor(storageEvents, maximumEventsPerCall);
    }

    async Task<DeliveryPlan> CreateDeliveryPlan(
        HandleEventsForPartitionState currentState,
        ObserverSubscription subscription,
        BoundedEventCursor events,
        CancellationToken cancellationToken)
    {
        // The pinned event types are exactly the ones that were read.
        var nonRedactionEventTypeIds = GetNonRedactionEventTypeIds();
        var subscriberContext = CreateSubscriberContext(subscription, currentState);
        var subscriberTimeout = await configurationProvider.GetSubscriberTimeoutForObserver(currentState.ObserverKey);
        await DrainAbandonedDeliveryBeforeHandling(subscription, currentState, cancellationToken);
        var legacyCallBounds = await configurationProvider.GetLegacyCallBoundsForObserver(currentState.ObserverKey, subscription);
        return new(currentState, events, subscriberContext, subscriberTimeout, nonRedactionEventTypeIds, subscription.Filters, legacyCallBounds);
    }

    async Task<Option<JobStepResult>> DeliverBatches(DeliveryPlan plan, PerformProgress progress, CancellationToken cancellationToken)
    {
        while (await plan.Events.MoveNext())
        {
            if (cancellationToken.IsCancellationRequested)
            {
                LogCancelled(progress.LastAttempted, plan.State.Partition);
                return ClosedResult(progress.LastHandled);
            }

            if (await IsClosedForResume(plan.State))
            {
                return ClosedResult(progress.LastHandled);
            }

            // The batch may have skipped events of a newly registered type. Reopen before delivering it
            // or advancing the scan past those events.
            if (progress.IsWildcard && await TryExpandEventTypesToRead(progress))
            {
                return Option<JobStepResult>.None();
            }

            var slices = await SlicesOf(plan);
            progress.Sliced = slices[0] is not null;
            for (var sliceIndex = 0; sliceIndex < slices.Count; sliceIndex++)
            {
                // Asking for the address can take a while, so whether to stop is checked after it, also for the first slice.
                await FollowCollapsingProjection(plan.State.Partition, cancellationToken);
                if (cancellationToken.IsCancellationRequested)
                {
                    LogCancelled(progress.LastAttempted, plan.State.Partition);
                    return ClosedResult(progress.LastHandled);
                }

                // The first slice was checked with the batch above; later ones are checked like later batches.
                if (sliceIndex > 0 && await IsClosedForResume(plan.State))
                {
                    return ClosedResult(progress.LastHandled);
                }

                var slice = slices[sliceIndex];
                var handleEventsResult = await HandleBatch(InRebuild(plan, progress.Rebuild), slice, cancellationToken);
                if (_subscriber is IWebhookObserverSubscriber && cancellationToken.IsCancellationRequested)
                {
                    return CancelledResult(plan.State.Partition, progress.LastHandled);
                }

                var outcome = progress.Rebuild is { } rebuild
                    ? await ApplyRebuildResult(plan, progress, rebuild, handleEventsResult, slice, cancellationToken)
                    : await ApplyBatchResult(plan, progress, handleEventsResult, slice, cancellationToken);
                if (outcome.Result is { } stopped) return stopped;
                if (outcome.Failure is { } failure) return await FailBatch(plan.State, progress, failure);
            }

            progress.LastScanned = GetLastScanned(progress.LastScanned, plan.Events);
        }

        if (progress.Rebuild is { } finished)
        {
            var outcome = await FinishRebuild(plan, progress, finished, cancellationToken);
            if (outcome.Result is { } stopped) return stopped;
            if (outcome.Failure is { } failure) return await FailBatch(plan.State, progress, failure);
        }
        else
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        LogHandledAll(plan.State, progress.LastHandled);
        return JobStepResult.Succeeded(CreateResult(progress.LastHandled) with
        {
            LastScannedEventSequenceNumber = progress.LastScanned,
            AllReadEventsAcknowledged = progress.AllReadEventsAcknowledged,
            ReadModelReplaced = progress.ReadModelReplaced,
            EventTypesRead = _generationPins,
            FiltersApplied = ObserverDurableSubscriptionFilters.From(plan.Filters ?? ObserverFilters.None)
        });
    }

    async Task<bool> IsClosedForResume(HandleEventsForPartitionState currentState) =>
        (currentState.EpisodeId is not null || _subscriber is IWebhookObserverSubscriber) &&
        !await _observer.CanResumeFailedPartition(currentState.Partition, currentState.EpisodeId, currentState.DeferralId);

    async Task<IReadOnlyList<AppendedEvent[]?>> SlicesOf(DeliveryPlan plan)
    {
        if (!plan.LegacyCallBounds.IsBounded)
        {
            return [null];
        }

        try
        {
            var prepared = ObserverEventPreparation.Prepare(plan.State.EventObservationState, plan.Events.Current, plan.NonRedactionEventTypeIds, plan.Filters);
            if (prepared.Length == 0)
            {
                return [null];
            }

            var decrypted = await DecryptEvents(prepared);
            return [.. plan.LegacyCallBounds.Split(decrypted).Select(slice => slice.ToArray())];
        }
        catch (Exception)
        {
            // Hand the batch over unsliced so the existing failure handling reports the preparation failure.
            return [null];
        }
    }

    async Task<HandledBatch> HandleBatch(DeliveryPlan plan, AppendedEvent[]? slice, CancellationToken cancellationToken)
    {
        if (_subscriber is IWebhookObserverSubscriber or IAmOwnedByClient)
        {
            return await TryHandleEvents(plan, slice, cancellationToken);
        }

        var retrying = false;
        return await TransientTimeouts.RetryOnceOnTimeout(
            async () =>
            {
                // A second attempt is a new call, and the address can have changed while the first one timed out.
                if (retrying)
                {
                    await FollowCollapsingProjection(plan.State.Partition, cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                return await TryHandleEvents(plan, slice, cancellationToken);
            },
            TransientRetryDelay,
            timeout =>
            {
                retrying = true;
                logger.RetryingAfterTimeout(plan.State.Partition, TransientTimeouts.ShortMessageFor(timeout));
            },
            cancellationToken);
    }

    async Task<BatchOutcome> ApplyBatchResult(DeliveryPlan plan, PerformProgress progress, HandledBatch handleEventsResult, AppendedEvent[]? slice, CancellationToken cancellationToken)
    {
        if (handleEventsResult.TryGetException(out var handleEventsException))
        {
            var failure = FailureOf(handleEventsException);
            progress.LastAttempted = (slice ?? plan.Events.Current).First().Context.SequenceNumber;
            return BatchOutcome.Fail(failure);
        }

        if (handleEventsResult.TryGetResult(out var handledEventsResult))
        {
            var (eventObserverResult, handledEvents) = handledEventsResult;
            if (!AcknowledgesAll(eventObserverResult, handledEvents))
            {
                progress.AllReadEventsAcknowledged = false;
            }

            return await ApplyObserverResult(plan, progress, new(eventObserverResult, handledEvents, slice), cancellationToken);
        }

        // A batch filtered out before delivery has no subscriber answer to acknowledge.
        return BatchOutcome.Continue;
    }

    async Task<BatchOutcome> ApplyObserverResult(DeliveryPlan plan, PerformProgress progress, ObservedBatch batch, CancellationToken cancellationToken) =>
        batch.Result.State switch
        {
            ObserverSubscriberState.Ok => await ApplyOk(plan, progress, batch, cancellationToken),
            ObserverSubscriberState.Deferred => await ApplyDeferred(plan, progress, batch, cancellationToken),
            ObserverSubscriberState.Failed => await ApplyFailed(plan, progress, batch, cancellationToken),
            ObserverSubscriberState.Disconnected => ApplyDisconnected(plan, progress, batch),
            _ => await ApplyFailed(plan, progress, batch with { Result = FailedByUnknownAnswer(plan, batch.Result) }, cancellationToken)
        };

    ObserverSubscriberResult FailedByUnknownAnswer(DeliveryPlan plan, ObserverSubscriberResult answer)
    {
        logger.SubscriberAnsweredWithUnknownState(plan.State.Partition, answer.State);
        return ObserverSubscriberResult.Failed(answer.LastSuccessfulObservation, "The subscriber answered with an unknown state");
    }

    async Task<BatchOutcome> ApplyOk(DeliveryPlan plan, PerformProgress progress, ObservedBatch batch, CancellationToken cancellationToken)
    {
        RecordSuccessfulObservation(plan.State);
        progress.LastAttempted = EventSequenceNumber.Unavailable;

        // An accepted batch can hold nothing the subscriber handled. The progress already made still stands, so it is confirmed
        // again instead of being replaced, which also tells whether the run was closed in the meantime.
        if (!batch.Result.LastSuccessfulObservation.IsActualValue)
        {
            return await ReportFromWork(progress.LastHandled)
                ? BatchOutcome.Continue
                : BatchOutcome.Stop(ClosedResult(progress.LastHandled));
        }

        // Nothing was recorded for this batch when it is not committed, so it is neither checkpointed nor counted here: the next
        // run resumes from the last persisted checkpoint and counts it when it handles the batch again.
        return await CommitHandledEvents(plan, progress, batch, cancellationToken)
            ? BatchOutcome.Continue
            : BatchOutcome.Stop(ClosedResult(progress.LastHandled));
    }

    async Task<BatchOutcome> ApplyDeferred(DeliveryPlan plan, PerformProgress progress, ObservedBatch batch, CancellationToken cancellationToken)
    {
        if (batch.Result.HandledAnyEvents && !await CommitHandledEvents(plan, progress, batch, cancellationToken))
        {
            return BatchOutcome.Stop(ClosedResult(progress.LastHandled));
        }

        await ReportPartitionDeferred(plan.State, batch.Result.Deferral!);
        return BatchOutcome.Stop(JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(CreateResult(progress.LastHandled) with { Deferral = batch.Result.Deferral })));
    }

    async Task<BatchOutcome> ApplyFailed(DeliveryPlan plan, PerformProgress progress, ObservedBatch batch, CancellationToken cancellationToken)
    {
        var claimedHandledEvents = batch.Result.HandledAnyEvents;
        var eventObserverResult = batch.Result with { LastSuccessfulObservation = FailedDelivery.LastHandled(batch.Result.LastSuccessfulObservation, batch.HandledEvents) };
        batch = batch with { Result = eventObserverResult };
        var handledCount = EventCount.Zero;
        if (eventObserverResult.LastSuccessfulObservation.IsActualValue)
        {
            handledCount = (batch.Dispatched ?? plan.Events.Current).Count(_ => _.Context.SequenceNumber <= eventObserverResult.LastSuccessfulObservation);
        }

        var refusedRetry = plan.Context is { RetriesFailedPartition: true, RetryPosition: { IsActualValue: true } stored, RetryPositionDestination: not null } &&
            eventObserverResult.RefusedRetry is { } reported && reported.StoredPosition == stored
                ? eventObserverResult.RefusedRetry
                : null;
        var failure = refusedRetry is not null
            ? new BatchFailure([ObserverSubscriberResult.RefusedRetryReason], string.Empty, FailureKind.Handling, WebhookDeliveryFailurePolicy.ParkPartition)
            : new BatchFailure(
                eventObserverResult.ExceptionMessages.ToArray(),
                eventObserverResult.ExceptionStackTrace,
                FailureKind.Handling,
                eventObserverResult.FailurePolicy,
                eventObserverResult.WebhookGone);
        progress.LastAttempted = FailedDelivery.Position(eventObserverResult.LastSuccessfulObservation, batch.HandledEvents);

        // Committing also tells whether the run was closed in the meantime, and a closed run must not report a failure. When the
        // subscriber claimed events and none of them was handled, the progress already made is confirmed again to find that out.
        var isOpen = eventObserverResult.HandledAnyEvents
            ? await CommitHandledEvents(plan, progress, batch, cancellationToken)
            : !claimedHandledEvents || await ReportFromWork(progress.LastHandled);
        if (!isOpen)
        {
            return BatchOutcome.Stop(ClosedResult(progress.LastHandled));
        }

        if (refusedRetry is { } refusal)
        {
            progress.LastAttempted = refusal.Event;
        }
        // A buffered write can fail for an event in an earlier batch. The retry has to start at that event.
        else if (eventObserverResult.FailedPartition is not null && eventObserverResult.FailedAt.IsActualValue)
        {
            progress.LastAttempted = eventObserverResult.FailedAt;
        }

        logger.FailedHandlingEvents(plan.State.Partition, handledCount, progress.LastAttempted, progress.LastHandled);
        return BatchOutcome.Fail(failure);
    }

    BatchOutcome ApplyDisconnected(DeliveryPlan plan, PerformProgress progress, ObservedBatch batch)
    {
        progress.LastAttempted = batch.HandledEvents[0].Context.SequenceNumber;
        logger.EventHandlerDisconnected(plan.State.Partition, progress.LastHandled);
        return BatchOutcome.Fail(new([SubscriberDisconnected], string.Empty, FailureKind.Disconnected));
    }

    async Task<bool> CommitHandledEvents(DeliveryPlan plan, PerformProgress progress, ObservedBatch batch, CancellationToken cancellationToken)
    {
        var lastSuccessfulObservation = batch.Result.LastSuccessfulObservation;
        if (!await ReportFromWork(lastSuccessfulObservation)) return false;
        progress.LastHandled = lastSuccessfulObservation;
        await ReportHandledEvents(plan.State.Partition, batch.HandledEvents, lastSuccessfulObservation, cancellationToken);
        return true;
    }

    async Task<JobStepResult> FailBatch(HandleEventsForPartitionState currentState, PerformProgress progress, BatchFailure failure)
    {
        var failedAt = progress.LastAttempted.IsActualValue ? progress.LastAttempted : currentState.StartEventSequenceNumber;
        if (failure.Kind == FailureKind.Timeout && _subscriber is not IWebhookObserverSubscriber)
        {
            // The observer is not told yet: it is the grain that was too busy to answer, and the job runs the
            // step again before it reports the partition. A webhook timeout is different: it is a delivery
            // failure, so it is reported below and retried only by the webhook retry policy.
            logger.StepTimedOut(failure.Messages[0]);
            return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
                CreateResult(progress.LastHandled) with
                {
                    TransientFailure = new(currentState.Partition, failedAt, failure.Messages) { DeliveryFence = _deliveryFence }
                },
                failure.Messages,
                string.Empty));
        }

        await ReportPartitionFailed(currentState, failedAt, failure);
        return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
            CreateResult(progress.LastHandled),
            TransientTimeouts.ShortenForStep(failure.Messages),
            string.Empty));
    }

    void LogHandledAll(HandleEventsForPartitionState currentState, EventSequenceNumber lastHandled)
    {
        if (lastHandled == EventSequenceNumber.Unavailable)
        {
            using (logger.BeginObserverKeyScope(currentState.ObserverKey))
            {
                logger.HandledNoEvents(currentState.Partition);
            }
        }
        else
        {
            logger.HandledAllEvents(currentState.Partition, lastHandled);
        }
    }

    JobStepResult TimedOutResult(HandleEventsForPartitionState currentState, EventSequenceNumber lastHandled, Exception timeout, EventSequenceNumber? attempted = null)
    {
        // A grain call timing out is recorded once, briefly, and never escalated to the observer: the observer
        // is the grain that was too busy to answer.
        var message = TransientTimeouts.ShortMessageFor(timeout);
        logger.StepTimedOut(message);
        var messages = SubscriberTimeoutIdentity.IncludeIn(timeout, [message]);
        return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
            CreateResult(lastHandled) with
            {
                TransientFailure = new(currentState.Partition, attempted ?? NextFailedAt(currentState, lastHandled), messages)
            },
            messages,
            string.Empty));
    }

    async Task<Catch<JobStepResult>> FailedUnexpectedlyResult(HandleEventsForPartitionState currentState, EventSequenceNumber lastHandled, Exception e, EventSequenceNumber? attempted = null)
    {
        logger.FailedPerforming(e, nameof(HandleEventsForPartition));
        var failedAt = attempted ?? NextFailedAt(currentState, lastHandled);
        if (!await TryReportPartitionFailed(currentState, failedAt, e))
        {
            return UnreportedFailure(currentState.Partition, failedAt, lastHandled, e);
        }

        if (!lastHandled.IsActualValue)
        {
            return e;
        }

        logger.FailedWithPartialSuccess(e, lastHandled);
        return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(CreateResult(lastHandled), e));
    }

    JobStepResult CancelledResult(Key partition, EventSequenceNumber lastHandled)
    {
        LogCancelled(lastHandled, partition);
        return ClosedResult(lastHandled);
    }

    JobStepResult ClosedResult(EventSequenceNumber lastSuccessfullyHandled) =>
        JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(CreateResult(lastSuccessfullyHandled)));

    void LogCancelled(EventSequenceNumber lastHandledSequenceNumber, Key partition)
    {
        if (!lastHandledSequenceNumber.IsActualValue)
        {
            logger.CancelledBeforeHandlingAnyEvents(partition);
        }
        else
        {
            logger.CancelledAfterHandlingEvents(partition, lastHandledSequenceNumber);
        }
    }

    ObserverSubscriberContext CreateSubscriberContext(ObserverSubscription subscription, HandleEventsForPartitionState currentState)
    {
        var deliveryTarget = subscription.SubscriberType.IsAssignableTo(typeof(IAmOwnedByClient))
            ? _deliveryTarget
            : subscriberSelector.Select(subscription, currentState.Partition);
        return new(deliveryTarget.ConnectedClient ?? subscription.Arguments)
        {
            ReplayEpoch = currentState.ReplayEpoch,
            RetriesFailedPartition = currentState.RetriesFailedPartition,
            RetryPosition = currentState.RetryPosition,
            RetryPositionDestination = currentState.RetryPositionDestination,
            Origin = currentState.EpisodeId is not null || currentState.DeferralId is not null
                ? ObservationOrigin.Retry
                : currentState.EventObservationState.ToObservationOrigin()
        };
    }

    async Task DrainAbandonedDeliveryBeforeHandling(ObserverSubscription subscription, HandleEventsForPartitionState currentState, CancellationToken cancellationToken)
    {
        _abandonedDeliveryHold = subscription.SubscriberType.IsAssignableTo(typeof(IAmOwnedByClient))
            ? await configurationProvider.GetAbandonedDeliveryHoldForObserver(currentState.ObserverKey)
            : TimeSpan.Zero;
        if (_abandonedDeliveryHold <= TimeSpan.Zero) return;
        var drain = new AbandonedDeliveryDrain(_grainFactory, _clock, logger);
        foreach (var fence in (await _observer.GetDeliveryFences()).Where(fence => fence.Partition == currentState.Partition))
        {
            await drain.Until(fence, cancellationToken);
            await _observer.ReleaseDeliveryFence(fence.Partition, fence.ReleaseBy);
        }
    }

    async Task<HandledBatch> TryHandleEvents(DeliveryPlan plan, AppendedEvent[]? slice, CancellationToken cancellationToken)
    {
        try
        {
            // A slice is already prepared and decrypted.
            var eventsToHandle = slice ?? ObserverEventPreparation.Prepare(plan.State.EventObservationState, plan.Events.Current, plan.NonRedactionEventTypeIds, plan.Filters);
            if (eventsToHandle.Length != 0)
            {
                var decryptedEvents = slice ?? await DecryptEvents(eventsToHandle);
                var subscriberContext = plan.Context
                    .WithDeadlines(plan.Timeout, _abandonedDeliveryHold, _clock);
                _deliveryFence = AbandonedDeliveryDrain.Capture(_deliverySubscription, plan.State.Partition, _deliveryTarget, subscriberContext);
                var deliveryCancellation = _subscriber is IWebhookObserverSubscriber ? cancellationToken : CancellationToken.None;
                var result = await _subscriber!.OnNextWithin(plan.Timeout, plan.State.Partition, decryptedEvents, subscriberContext, _subscriberCallMeasurement, deliveryCancellation);
                return (result, decryptedEvents);
            }

            logger.NoMoreEventsToHandle(plan.State.Partition, plan.State.StartEventSequenceNumber, plan.State.EndEventSequenceNumber);
            return default(OneOf.Types.None);
        }
        catch (Exception ex)
        {
            if (TransientTimeouts.IsTimeout(ex) && _deliveryFence?.ReleaseBy is { } releaseBy)
            {
                await new AbandonedDeliveryDrain(_grainFactory, _clock, logger).Until(new(plan.State.Partition, releaseBy, _deliveryFence.Targets ?? []), CancellationToken.None);
            }
            logger.ErrorHandling(ex, plan.State.Partition);
            return ex;
        }
    }
}
