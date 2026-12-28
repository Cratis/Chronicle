// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    const int MaxPendingHandledCountPartitions = 512;
    const string UnknownSubscriberStateMessage = "The subscriber answered with an unknown state";

    readonly HandledEventsReportDeduplication _handledEventsReports = new();
    ObserverSubscription? _eventTypeSubscription;
    FrozenSet<EventTypeId> _subscribedEventTypeIds = [];

    /// <inheritdoc/>
    public Task SetHandledStats(EventSequenceNumber lastHandledEventSequenceNumber)
    {
        if (IsRetired || _removed || !_observerExists) return Task.CompletedTask;
        State = State with
        {
            LastHandledEventSequenceNumber = lastHandledEventSequenceNumber
        };
        RecordedHandlingState();

        return WriteStateAsync();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The counts are merged into what is pending for the partition and event type and the call returns, so a burst of
    /// reports from many job steps does not turn into a burst of storage writes inside this non-reentrant grain. They
    /// are made durable together by <see cref="FlushPendingHandledCounts"/> after at most
    /// <see cref="Configuration.Observers.WriteCoalescingInterval"/> seconds, or sooner once
    /// <see cref="MaxPendingHandledCountPartitions"/> partitions are pending. The call never waits for the flush; only
    /// when write coalescing is turned off does it make the counts durable before returning.
    /// A report a step sends again after a timeout is recognized by <see cref="HandledEventsReportDeduplication"/>
    /// and not taken twice.
    /// </remarks>
    public async Task ReportHandledEvents(Key partition, IReadOnlyDictionary<EventTypeId, EventCount> countsPerEventType, JobStepId reportedBy, EventSequenceNumber handledUpTo)
    {
        Skips.JobReported(partition);
        Skips.Delivered(partition, handledUpTo);
        CompleteHeldBackDelivery(partition, handledUpTo);
        if (IsRetired || _removed || !_observerExists) return;

        // A delivered held-back range is made durable now, not with the coalesced counts: a restart in between would otherwise
        // read the stale range back and deliver an event that already succeeded.
        // The ledger stays pending until a save is confirmed, so a retried report after a failed save writes it again.
        if (HeldBackLedgerNeedsPersistence && !CannotWriteState()) await WriteStateAsync();
        if (!_handledEventsReports.TryTake(reportedBy, partition, handledUpTo)) return;

        MergeHandledCounts(partition, countsPerEventType);
        await FlushOrScheduleHandledCounts();
    }

    /// <inheritdoc/>
    public async Task ReportHandledEventsBatch(JobStepId reportedBy, IReadOnlyList<Jobs.HandledEventsReport> reports)
    {
        foreach (var report in reports)
        {
            Skips.JobReported(report.Partition);
            Skips.Delivered(report.Partition, report.HandledUpTo);
            CompleteHeldBackDelivery(report.Partition, report.HandledUpTo);
        }

        if (IsRetired || _removed || !_observerExists) return;
        if (HeldBackLedgerNeedsPersistence && !CannotWriteState()) await WriteStateAsync();
        foreach (var report in reports)
        {
            if (_handledEventsReports.TryTake(reportedBy, report.Partition, report.HandledUpTo))
            {
                MergeHandledCounts(report.Partition, report.Counts);
            }
        }

        await FlushOrScheduleHandledCounts();
    }

    /// <inheritdoc/>
    public async Task Handle(Key partition, IEnumerable<AppendedEvent> events)
    {
        await BackfillBeforeLiveDelivery();
        await HandleLiveRun(partition, events, handoff: null);
    }

    /// <summary>
    /// Returns a new <see cref="ObserverState"/> with the running handled-event totals incremented by the
    /// counts of a single handled batch. The per-partition breakdown lives in the dedicated
    /// <see cref="IObserverHandledCountsStorage"/> and is not part of <see cref="ObserverState"/>.
    /// </summary>
    /// <param name="state">The current <see cref="ObserverState"/> to update.</param>
    /// <param name="countsPerEventType">The number of events handled in the batch, broken down by <see cref="EventTypeId"/>.</param>
    /// <returns>A new <see cref="ObserverState"/> with <see cref="ObserverState.HandledEventCount"/> and <see cref="ObserverState.HandledEventCountPerEventType"/> incremented accordingly.</returns>
    static ObserverState WithIncrementedRunningTotals(
        ObserverState state,
        IReadOnlyDictionary<EventTypeId, EventCount> countsPerEventType)
    {
        if (countsPerEventType.Count == 0)
        {
            return state;
        }

        var perEventType = new Dictionary<EventTypeId, EventCount>(state.HandledEventCountPerEventType);
        var total = 0UL;
        foreach (var (eventTypeId, count) in countsPerEventType)
        {
            total += count.Value;
            perEventType[eventTypeId] = perEventType.GetValueOrDefault(eventTypeId, EventCount.Zero) + count.Value;
        }

        return state with
        {
            HandledEventCount = state.HandledEventCount + total,
            HandledEventCountPerEventType = perEventType
        };
    }

    /// <summary>
    /// Returns a new <see cref="ObserverState"/> with the given partition's contribution subtracted from the
    /// running handled-event totals. Used when a partition replay begins; the partition's counts come from the
    /// dedicated <see cref="IObserverHandledCountsStorage"/>.
    /// </summary>
    /// <param name="state">The current <see cref="ObserverState"/> to update.</param>
    /// <param name="partitionCounts">The partition's handled-event counts, broken down by <see cref="EventTypeId"/>.</param>
    /// <returns>A new <see cref="ObserverState"/> with the partition's counts subtracted from the aggregates.</returns>
    static ObserverState WithSubtractedPartitionHandledEventCounts(
        ObserverState state,
        Dictionary<EventTypeId, EventCount> partitionCounts)
    {
        if (partitionCounts.Count == 0)
        {
            return state;
        }

        var perEventType = new Dictionary<EventTypeId, EventCount>(state.HandledEventCountPerEventType);
        var totalForPartition = 0UL;
        foreach (var (eventTypeId, count) in partitionCounts)
        {
            totalForPartition += count.Value;
            if (perEventType.TryGetValue(eventTypeId, out var existing))
            {
                var newCount = existing.Value > count.Value ? existing.Value - count.Value : 0UL;
                if (newCount == 0)
                {
                    perEventType.Remove(eventTypeId);
                }
                else
                {
                    perEventType[eventTypeId] = newCount;
                }
            }
        }

        var newTotal = state.HandledEventCount.Value > totalForPartition
            ? state.HandledEventCount.Value - totalForPartition
            : 0UL;

        return state with
        {
            HandledEventCount = newTotal,
            HandledEventCountPerEventType = perEventType
        };
    }

    static string? TraceParentOf(Activity? delivery) =>
        delivery is { Recorded: true, IdFormat: ActivityIdFormat.W3C } ? delivery.Id : null;

    static string FailureKindCode(FailureKind kind) => kind switch
    {
        FailureKind.Handling => "handling",
        FailureKind.Timeout => "timeout",
        FailureKind.Disconnected => "disconnected",
        FailureKind.WaitingForHandler => "waiting_for_handler",
        _ => "unknown"
    };

    void MergeHandledCounts(Key partition, IReadOnlyDictionary<EventTypeId, EventCount> countsPerEventType)
    {
        if (countsPerEventType.Count > 0)
        {
            // Once handled events are reported for the partition its replay may have run, so what it replaces must not be counted again.
            _countsRemovedForReplay.Remove(partition);
            if (!_pendingHandledCounts.TryGetValue(partition, out var pending))
            {
                pending = [];
                _pendingHandledCounts[partition] = pending;
            }

            foreach (var (eventTypeId, count) in countsPerEventType)
            {
                pending[eventTypeId] = pending.GetValueOrDefault(eventTypeId, EventCount.Zero) + count.Value;
            }
        }
    }

    async Task FlushOrScheduleHandledCounts()
    {
        if (_writeCoalescingInterval <= TimeSpan.Zero)
        {
            await FlushPendingHandledCounts();
            return;
        }

        if (_pendingHandledCounts.Count >= MaxPendingHandledCountPartitions ||
            _pendingLivePartitionCounts.Count >= MaxPendingHandledCountPartitions)
        {
            BringCoalescedWriteForward();
            return;
        }

        EnsureCoalescedWriteTimer();
    }

    void BringCoalescedWriteForward()
    {
        if (_coalescedWriteBroughtForward)
        {
            return;
        }

        _coalescedWriteTimer?.Dispose();
        _coalescedWriteBroughtForward = true;
        _coalescedWriteTimer = this.RegisterGrainTimer(
            FlushCoalescedWritesFromTimer,
            new GrainTimerCreationOptions { DueTime = TimeSpan.Zero, Period = Timeout.InfiniteTimeSpan });
    }

    void EnsureCoalescedWriteTimer()
    {
        if (_coalescedWriteTimer is not null ||
            (_pendingHandledCounts.Count == 0 && _pendingLivePartitionCounts.Count == 0 && !_failureStateWritePending))
        {
            return;
        }

        _coalescedWriteTimer = this.RegisterGrainTimer(
            FlushCoalescedWritesFromTimer,
            new GrainTimerCreationOptions { DueTime = _writeCoalescingInterval, Period = Timeout.InfiniteTimeSpan });
    }

    /// <summary>
    /// Registers the retry reminders and writes the observer state for the partition failures recorded since the last flush.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task FlushPendingFailures()
    {
        if (!_failureStateWritePending && _pendingRetryReminders.Count == 0)
        {
            return;
        }

        await _alertMutationLock.WaitAsync();
        try
        {
            if (await RelinquishOwnershipIfMoved()) return;

            var reminders = _pendingRetryReminders;
            _pendingRetryReminders = [];
            _failureStateWritePending = false;
            if (IsRetired || _removed || !_observerExists)
            {
                return;
            }

            try
            {
                var registered = new HashSet<FailedPartitionId>();
                foreach (var (failureId, retryDelay) in reminders)
                {
                    if (!IsQuarantined && Failures.Partitions.Any(_ => _.Id == failureId && CanBeRetried(_)))
                    {
                        await RegisterPartitionRetryWakeup(failureId, retryDelay);
                        registered.Add(failureId);
                    }
                }

                await WriteStateAsync();
                await ReleaseFailedPartitionWakeup(registered: registered);
            }
            catch
            {
                foreach (var (failureId, retryDelay) in reminders)
                {
                    _pendingRetryReminders.TryAdd(failureId, retryDelay);
                }

                _failureStateWritePending = true;
                throw;
            }
        }
        finally
        {
            _alertMutationLock.Release();
        }
    }

    async Task FlushCoalescedWritesFromTimer(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _coalescedWriteTimer?.Dispose();
        _coalescedWriteTimer = null;
        _coalescedWriteBroughtForward = false;
        await FlushPendingHandledCounts();
        await FlushPendingFailures();
    }

    void RestorePendingHandledCounts(IEnumerable<KeyValuePair<Key, Dictionary<EventTypeId, EventCount>>> notWritten)
    {
        foreach (var (partition, counts) in notWritten)
        {
            if (!_pendingHandledCounts.TryGetValue(partition, out var pending))
            {
                _pendingHandledCounts[partition] = counts;
                continue;
            }

            foreach (var (eventTypeId, count) in counts)
            {
                pending[eventTypeId] = pending.GetValueOrDefault(eventTypeId, EventCount.Zero) + count.Value;
            }
        }
    }

    FrozenSet<EventTypeId> SubscribedEventTypeIds()
    {
        if (!ReferenceEquals(_eventTypeSubscription, _subscription))
        {
            _subscribedEventTypeIds = _subscription.EventTypes.Select(static eventType => eventType.Id).ToFrozenSet();
            _eventTypeSubscription = _subscription;
        }

        return _subscribedEventTypeIds;
    }

    ObserverRunPreparationContext ContextForRunPreparation()
    {
        var subscribesToAllEvents = State.SubscribesToAllEvents;
        return new(
            _pageFloor ?? State.NextEventSequenceNumber,
            subscribesToAllEvents,
            subscribesToAllEvents ? _subscribedEventTypeIds : SubscribedEventTypeIds(),
            _subscription.Filters);
    }

    void RecordInapplicableRun(Key partition, EventSequenceNumber observedTail)
    {
        State = State with
        {
            NextEventSequenceNumber = CursorBeforePending(partition, CursorAfter(observedTail.Next())),
            TailEventSequenceNumber = TailAfter(observedTail)
        };
        RecordedHandlingState();
    }

    async Task HandleLiveRun(Key partition, IEnumerable<AppendedEvent> events, LiveHandoff? handoff, PageSettlement? page = null)
    {
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        if (!events.Any())
        {
            return;
        }

        if (!ShouldHandleEvent(partition))
        {
            var remembered = RememberHeldBackDeliveries(partition, events);
            NoteHeldBackEvents(partition, events);
            if (page is not null && RefusedEventsHaveOwner(partition, events)) SettlePagePartition(page, partition);

            // The ledger is memory-only otherwise: a reactivation before the handover would leave these events without an owner (#4583).
            if (remembered && HeldBackPersistenceAllowed) await WriteStateAsync();
            return;
        }

        NoteHandledAfterWake();
        using var span = activitySource.Handle();
        span?.Activity?.Tag(_observerKey);
        span?.Activity?.Tag(Definition.Type);
        if (span?.Activity is { IsAllDataRequested: true } activity && events.TryGetNonEnumeratedCount(out var eventCount))
        {
            activity.TagEventCount(eventCount);
        }

        try
        {
            await HandleEventsForPartition(partition, events, span?.Activity, handoff, page);
        }
        catch (Exception ex)
        {
            span?.Activity?.RecordFailure(ex);

            // The repair below can write and start jobs, so it has to see the position the page is left at.
            if (page is not null) LowerCursorToPendingPageEvent();
            throw;
        }
        finally
        {
            if (handoff is null) await EvaluateAndRepairMissedDeliveries();
        }
    }

    async Task HandleEventsForPartition(Key partition, IEnumerable<AppendedEvent> events, Activity? activity, LiveHandoff? handoff, PageSettlement? page)
    {
        var preparationContext = ContextForRunPreparation();
        if (handoff is not null)
        {
            // The handoff already applied the queue's type and filter selection, including matching redactions.
            preparationContext = preparationContext with { SubscribesToAllEvents = true, Filters = null };
        }

        var prepared = ObserverRunPreparation.Prepare(events, preparationContext);
        var observedTailEventSequenceNumber = prepared.ObservedTail;

        // An observer subscribed to all events has no fixed event type list to match against - every event is
        // of interest to it by definition, so this "none of these events are ones we're subscribed to" fast
        // path never applies to it.
        if (!prepared.IsApplicable)
        {
            SettlePagePartition(page, partition);
            RecordInapplicableRun(partition, observedTailEventSequenceNumber);
            await WriteProgressStateDebounced();
            return;
        }

        var failed = false;
        var failureKind = FailureKind.Unknown;
        Exception? failureException = null;
        var failurePolicy = WebhookDeliveryFailurePolicy.Retry;
        WebhookGoneDelivery? webhookGone = null;
        var exceptionMessages = Enumerable.Empty<string>();
        var exceptionStackTrace = string.Empty;
        var tailEventSequenceNumber = preparationContext.NextEventSequenceNumber;

        if (handoff is null && await RepairDiscardedDeliveries(partition, events, tailEventSequenceNumber))
        {
            if (HasStoredOwner(partition)) SettlePagePartition(page, partition);
            return;
        }

        var eventsToHandle = prepared.EventsToHandle;
        var rangeSubscription = _subscription;
        var rangeRun = _partitionProgressRun;
        var rangeInvalidations = _partitionProgressInvalidations;
        if (eventsToHandle.Length > 0 && _partitionReadRanges.ContainsKey(partition))
        {
            eventsToHandle = eventsToHandle.Where(@event =>
            {
                if (!WasDeliveredByPartitionJob(partition, @event)) return true;
                Skips.Delivered(partition, @event.Context.SequenceNumber);
                return false;
            }).ToArray();
            if (eventsToHandle.Length == 0)
            {
                SettlePagePartition(page, partition);
                if (await AdvanceThroughPartitionResults(partition, prepared.EventsToHandle[^1].Context.SequenceNumber)) await WriteProgressStateDebounced();
                return;
            }
        }
        var configuration = await configurationProvider.GetFor(_observerKeyText).WaitAsync(handoff?.Deadline ?? CancellationToken.None);
        if (handoff is not null && !IsCurrentLiveHandoff(handoff)) return;

        // A catch-up that already held the partition can have read past these events, so only one started for them owns them.
        var wasHeldByCatchUp = IsHeldByCatchUp(partition);
        if (ExceedsLiveBudget(configuration, eventsToHandle.Length) &&
            (handoff is not null || await HandOverLargeLiveBatchToCatchUp(partition, eventsToHandle)))
        {
            if (!wasHeldByCatchUp && HasStoredOwner(partition)) SettlePagePartition(page, partition);
            return;
        }

        var numEventsSuccessfullyHandled = EventCount.Zero;
        var stateChanged = false;
        IReadOnlyDictionary<EventTypeId, EventCount> handledCountsPerEventType = ImmutableDictionary<EventTypeId, EventCount>.Empty;
        if (await CanDispatchDelivery(partition, eventsToHandle) && (handoff is null || IsCurrentLiveHandoff(handoff)))
        {
            // Only a delivery that reaches the subscriber can race a catch-up; a hand-over holds its partition instead.
            using var delivery = BeginLiveDelivery();

            // Record this partition as in-flight on the observer state and make it durable *before* the subscriber
            // is invoked. If the silo dies between this point and the post-handling state write, the marker survives
            // on the reloaded observer state and drives partition catch-up on the next activation. A stalled marker
            // write ends the delivery before dispatch because the save outcome is unknown.
            DeliveryFenceContext? deliveryFence = null;
            var inFlightPartitions = new HashSet<Key>(State.InFlightPartitions) { partition };
            State = State with { InFlightPartitions = inFlightPartitions };
            RecordedHandlingState();
            await WriteStateAsync(ObserverStateWriteCause.InFlightMarker);

            // The handoff deadline bounds only the gap read. From here on, ownership and the ordinary live
            // subscriber timeout bound delivery, as they do for any live delivery.
            if (!_observerExists || (handoff is not null && !OwnsLiveHandoff(handoff))) return;

            using (new WriteSuspension(this))
            {
                try
                {
                    var firstEvent = prepared.EventsToHandle[0];
                    tailEventSequenceNumber = firstEvent.Context.SequenceNumber;

                    // Where the retry starts, for every answer that fails the partition.
                    EventSequenceNumber RetryStartFor(ObserverSubscriberResult answer)
                    {
                        // A buffered projection write can fail for an event before this delivery. The retry has to start at that event.
                        if (answer.FailedAt.IsActualValue && (answer.WebhookGone is not null || answer.FailedPartition == partition))
                        {
                            return answer.FailedAt;
                        }

                        // A recovered retry reports its start as handled, so it has to start at an event that exists. Repeating
                        // the last delivered event is safer than skipping an event stored later at the number after it.
                        return answer.HandledAnyEvents
                            ? (eventsToHandle.FirstOrDefault(_ => _.Context.SequenceNumber > answer.LastSuccessfulObservation) ?? eventsToHandle[^1]).Context.SequenceNumber
                            : firstEvent.Context.SequenceNumber;
                    }

                    var decryptedEvents = await DecryptEvents(eventsToHandle);
                    if (handoff is not null && !OwnsLiveHandoff(handoff)) return;

                    var subscriberTimeout = GetLiveSubscriberTimeout(configuration.GetSubscriberTimeout());
                    var hold = await GetClientDeliveryHold();
                    if (handoff is not null && !OwnsLiveHandoff(handoff)) return;

                    ObserverSubscriberResult result;
                    while (true)
                    {
                        if (eventsToHandle.Length != prepared.EventsToHandle.Length &&
                            (!IsPartitionProgressRun(rangeSubscription, rangeRun) || rangeInvalidations != _partitionProgressInvalidations))
                        {
                            eventsToHandle = prepared.EventsToHandle;
                            decryptedEvents = await DecryptEvents(eventsToHandle);
                            if (handoff is not null && !OwnsLiveHandoff(handoff)) return;
                        }

                        var target = subscriberSelector.Select(_subscription, partition);

                        // A webhook partition has one non-interleavable activation across live delivery and jobs,
                        // independent of which silo owns the observer or executes the job.
                        var siloAddress = typeof(IWebhookObserverSubscriber).IsAssignableFrom(_subscription.SubscriberType)
                            ? SiloAddress.Zero
                            : target.SiloAddress;
                        var key = _subscription.GetSubscriberKeyFor(partition, siloAddress);

                        if (_prefetchedPartitions.Remove(partition, out var prefetched) &&
                            eventsToHandle.All(@event => prefetched.Events.Any(_ => _.Context.SequenceNumber == @event.Context.SequenceNumber)) &&
                            !(prefetched.Failure is null && prefetched.Result!.State == ObserverSubscriberState.Disconnected && target.ConnectedClient is not null && _subscription.Targets.Count > 1))
                        {
                            // The page this partition belongs to has already been delivered; this is its settlement.
                            deliveryFence = prefetched.Fence;
                            if (prefetched.Failure is not null)
                            {
                                throw prefetched.Failure;
                            }

                            result = prefetched.Result!;
                            break;
                        }

                        var subscriber = (GrainFactory.GetGrain(_subscription.SubscriberType, key) as IObserverSubscriber)!;
                        var context = new ObserverSubscriberContext(target.ConnectedClient ?? _subscription.Arguments)
                        {
                            Origin = ObservationOrigin.Live,
                            TraceParent = TraceParentOf(activity)
                        }.WithDeadlines(subscriberTimeout, hold, _clock);
                        deliveryFence = AbandonedDeliveryDrain.Capture(_subscription, partition, target, context);
                        result = await subscriber.OnNextWithin(subscriberTimeout, partition, decryptedEvents, context, SubscriberCallMeasurement, CancellationToken.None);
                        if (handoff is not null && !OwnsLiveHandoff(handoff)) return;

                        // A disconnected result from one client instance only removes that instance —
                        // the batch is retried against the remaining instances. Only when the last
                        // instance is gone does the observer unsubscribe (below).
                        if (result.State == ObserverSubscriberState.Disconnected &&
                            target.ConnectedClient is not null &&
                            _subscription.Targets.Count > 1)
                        {
                            logger.ClientInstanceDisconnectedRetryingWithRemaining(target.ConnectedClient.ConnectionId, partition);
                            RemoveSubscriberTarget(target);
                            continue;
                        }

                        break;
                    }

                    numEventsSuccessfullyHandled = result.HandledAnyEvents
                        ? eventsToHandle.Count(_ => _.Context.SequenceNumber <= result.LastSuccessfulObservation)
                        : EventCount.Zero;

                    if (result.State == ObserverSubscriberState.Deferred)
                    {
                        if (handoff is not null) HoldLaterLiveRuns(handoff);
                        await RecordPartitionDeferral(partition, result.Deferral!, null, null, default, false, page);
                        if (handoff is not null && !OwnsLiveHandoff(handoff)) return;
                        stateChanged = true;
                    }
                    else if (result.State == ObserverSubscriberState.Failed)
                    {
                        failed = true;
                        failureKind = FailureKind.Handling;
                        failurePolicy = result.FailurePolicy;
                        webhookGone = result.WebhookGone;
                        exceptionMessages = result.ExceptionMessages;
                        exceptionStackTrace = result.ExceptionStackTrace;
                        tailEventSequenceNumber = RetryStartFor(result);
                    }
                    else if (result.State == ObserverSubscriberState.Disconnected)
                    {
                        // The batch is not advanced, so whatever subscription takes over catches up from the same position.
                        if (handoff is not null) return;
                        SettleHandledPageEvents(page, partition, eventsToHandle, result);
                        LowerCursorToPendingPageEvent();
                        if (_resumingFromDormancy) LeaveDepartedClientWhileWaking();
                        else await PromoteSupersededRegistrationOrUnsubscribe();
                        stateChanged = true;
                    }
                    else if (result.State != ObserverSubscriberState.Ok)
                    {
                        failed = true;
                        failureKind = FailureKind.Handling;
                        exceptionMessages = [UnknownSubscriberStateMessage];
                        tailEventSequenceNumber = RetryStartFor(result);
                    }

                    if (result.State == ObserverSubscriberState.Ok) SettleHandledPageEvents(page, partition, eventsToHandle, result);

                    if (numEventsSuccessfullyHandled > 0)
                    {
                        stateChanged = true;
                        State = State with
                        {
                            NextEventSequenceNumber = CursorBeforePending(partition, CursorAfter(result.LastSuccessfulObservation.Next())),
                            TailEventSequenceNumber = TailAfter(observedTailEventSequenceNumber)
                        };
                        var previousLastHandled = State.LastHandledEventSequenceNumber;
                        var shouldSetLastHandled =
                            previousLastHandled == EventSequenceNumber.Unavailable ||
                            previousLastHandled < result.LastSuccessfulObservation;
                        State = State with
                        {
                            LastHandledEventSequenceNumber = shouldSetLastHandled
                                ? result.LastSuccessfulObservation
                                : previousLastHandled,
                        };

                        CompleteHeldBackDelivery(partition, result.LastSuccessfulObservation);

                        // The handoff read everything from its start, so it also delivered what was held back in that range.
                        // An ordinary live delivery says nothing about an earlier event that was skipped.
                        if (handoff is not null) Skips.HandedOver(partition, handoff.Start, result.LastSuccessfulObservation);
                        var handledEvents = decryptedEvents.Where(_ => _.Context.SequenceNumber <= result.LastSuccessfulObservation);
                        handledCountsPerEventType = handledEvents.CountByEventType();
                        State = WithIncrementedRunningTotals(State, handledCountsPerEventType);
                        RecordedHandlingState();
                    }
                }
                catch (Exception ex)
                {
                    if (handoff is not null && !OwnsLiveHandoff(handoff)) return;
                    failed = true;
                    failureKind = ex.ToFailureKind();
                    failureException = ex;
                    var responseTimeoutSummary = SubscriberResponseTimedOut.SummaryFor(ex);
                    exceptionMessages = SubscriberTimeoutIdentity.IncludeIn(ex, responseTimeoutSummary is not null ? [responseTimeoutSummary] : ex.GetAllMessages().ToArray());
                    exceptionStackTrace = ex.StackTrace ?? string.Empty;
                }
            }

            try
            {
                // The in-flight marker has served its purpose now that the outcome is known, so clear it before the
                // outcome is persisted — whichever state write happens below carries the removal. A partition that
                // failed is recovered through FailedPartitions storage, so keeping its marker would only force a
                // redundant catch-up for events we already know about.
                var remainingInFlight = new HashSet<Key>(State.InFlightPartitions);
                remainingInFlight.Remove(partition);
                State = State with { InFlightPartitions = remainingInFlight };
                RecordedHandlingState();

                await RecordHandlingOutcome();

                if (stateChanged)
                {
                    await WriteStateAsync(ObserverStateWriteCause.AfterHandling);
                }

                if (_observerExists)
                {
                    await CoalesceLiveHandledCounts(partition, handledCountsPerEventType);
                }
            }
            catch (Exception ex)
            {
                activity?.RecordFailure(ex);
                logger.ObserverFailedForUnknownReasonsAfterHandlingEvents(ex);
            }

            async Task RecordHandlingOutcome()
            {
                if (!failed)
                {
                    _metrics?.SuccessfulObservation(replay: false);
                    return;
                }

                if (handoff is not null) HoldLaterLiveRuns(handoff);
                if (failureException is not null) activity?.RecordFailure(failureException);
                else activity?.RecordFailure(FailureKindCode(failureKind));
                if (await RecordPartitionFailure(partition, tailEventSequenceNumber, exceptionMessages, exceptionStackTrace, failureKind, null, null, new PartitionFailureContext(failurePolicy, deliveryFence) { WebhookGone = webhookGone }) &&
                    HasStoredOwner(partition))
                {
                    SettlePagePartition(page, partition);
                }
            }
        }
        else if (eventsToHandle.Length == 0 || HasStoredOwner(partition))
        {
            // Nothing was left to deliver, or the delivery is still fenced and the failure recorded for it owns the events.
            SettlePagePartition(page, partition);
        }
    }

    IObserverHandledCountsStorage GetObserverHandledCountsStorage() =>
        storage
            .GetEventStore(_observerKey.EventStore)
            .GetNamespace(_observerKey.Namespace)
            .ObserverHandledCounts;

    async Task<AppendedEvent[]> DecryptEvents(IEnumerable<AppendedEvent> events)
    {
        var kind = _subscription.SubscriberType.GetSubscriptionKind();
        var external = kind.UsesClientReleaseValues();
        var strict = kind == ObserverSubscriptionKind.EventStoreSubscription;
        if (_subscription.GenerationDelivery == EventGenerationDelivery.Pinned)
        {
            var release = eventGenerationRelease ?? throw new EventGenerationDeliveryNotSupported();
            if (strict)
            {
                return await EventCompliance.ReleaseForForwarding(() => release.ReleaseStrict(_observerKey.EventStore, _subscription.EventTypes, _eventTypeSchemas, events));
            }

            return external
                ? await release.ReleaseForExternalObserver(_observerKey.EventStore, _subscription.EventTypes, _eventTypeSchemas, events)
                : await release.Release(_observerKey.EventStore, _subscription.EventTypes, _eventTypeSchemas, events);
        }

        var eventsToDecrypt = events as AppendedEvent[] ?? events.ToArray();
        await storage.GetEventStore(_observerKey.EventStore).EventTypes.EnsureSchemasFor(_eventTypeSchemas, eventsToDecrypt);
        if (strict)
        {
            return await EventCompliance.ReleaseForForwarding(() => eventCompliance.ReleaseStrict(eventsToDecrypt, _eventTypeSchemas));
        }

        return external
            ? await eventCompliance.ReleaseForExternalObserver(eventsToDecrypt, _eventTypeSchemas)
            : await eventCompliance.Release(eventsToDecrypt, _eventTypeSchemas);
    }

    bool ShouldHandleEvent(Key partition)
    {
        if (IsRetired || _removed || !_observerExists) return false;
        if (!_subscription.IsSubscribed)
        {
            logger.ObserverIsNotSubscribed();
            return false;
        }

        if (Failures.IsFailed(partition))
        {
            logger.PartitionIsFailed(partition);
            return false;
        }

        if (IsQuarantined || State.RunningState != ObserverRunningState.Active)
        {
            logger.ObserverIsNotActive();
            return false;
        }

        if (_isPreparingCatchup || IsCheckingTerminalCatchUp)
        {
            logger.ObserverIsPreparingCatchup();
            return false;
        }

        if (State.ReplayingPartitions.Contains(partition) || _pendingPartitionReplays.ContainsKey(partition))
        {
            logger.PartitionReplayingCannotHandleNewEvents(partition);
            return false;
        }

        if (IsHeldByCatchUp(partition) || HasCatchUpSkip(partition))
        {
            if (_walkingEveryPartition) logger.CatchUpWalkCoversNewEvents(partition);
            else logger.PartitionCatchingUpCannotHandleNewEvents(partition);
            return false;
        }

        return true;
    }

    void HandleNewLastHandledEvent(EventSequenceNumber lastHandledEvent)
    {
        if (!RecordLastHandledEvent(lastHandledEvent)) return;
        if (State.NextEventSequenceNumber <= lastHandledEvent)
        {
            State = State with { NextEventSequenceNumber = lastHandledEvent.Next() };
            RecordedHandlingState();
        }
    }

    bool RecordLastHandledEvent(EventSequenceNumber lastHandledEvent)
    {
        if (!lastHandledEvent.IsActualValue)
        {
            logger.LastHandledEventIsNotActualValue();
            return false;
        }

        var advancesLastHandled = State.LastHandledEventSequenceNumber == EventSequenceNumber.Unavailable ||
                                  State.LastHandledEventSequenceNumber < lastHandledEvent;
        var newLastHandledEvent = advancesLastHandled ? lastHandledEvent : State.LastHandledEventSequenceNumber;
        State = State with { LastHandledEventSequenceNumber = newLastHandledEvent };
        RecordedHandlingState();
        return true;
    }

    /// <summary>
    /// Persists a progress-only advance of <see cref="ObserverState.NextEventSequenceNumber"/> — the observer
    /// moving past a batch that held nothing it is subscribed to — subject to debouncing.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The in-memory state has already advanced when this is called; the write is deferred until
    /// <see cref="Configuration.Observers.StatePersistenceBatchInterval"/> progress-only batches have accumulated (any other
    /// state write flushes it sooner, and the watchdog and deactivation flush it on their own cadence). Because
    /// catch-up (<see cref="CatchUp"/>) always resumes from the last persisted <see cref="ObserverState.NextEventSequenceNumber"/>
    /// and observers are idempotent, a crash between debounced writes only re-scans events the observer had already
    /// skipped — no event is lost or handled twice. This deliberately relaxes per-batch durability of progress in
    /// exchange for removing the dominant write on selective observers.
    /// </remarks>
    async Task WriteProgressStateDebounced()
    {
        _debouncedProgressWrites++;
        if (_debouncedProgressWrites >= _statePersistenceBatchInterval)
        {
            await WriteStateAsync(ObserverStateWriteCause.DebouncedProgress);
        }
    }

    /// <summary>
    /// Flushes a progress-only advance that debouncing has left unpersisted, writing the observer state only when
    /// there is a pending advance.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task FlushDebouncedProgressState()
    {
        await FlushPendingHandledCounts();
        await FlushPendingFailures();
        if (_debouncedProgressWrites > 0)
        {
            await WriteStateAsync(ObserverStateWriteCause.DebouncedProgress);
        }
    }

    void RememberHandledEventsReportsForTheResponseTimeout()
    {
        _handledEventsReports.Window = HandledEventsReportDeduplication.WindowFor(ResponseTimeout());
    }
}
