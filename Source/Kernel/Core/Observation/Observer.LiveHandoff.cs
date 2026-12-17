// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    static readonly TimeSpan _liveHandoffTimeout = TimeSpan.FromSeconds(10);
    LiveHandoff? _liveHandoffOwed;
    LiveHandoff? _handingOffToLive;
    IGrainTimer? _liveHandoffTimer;
    IGrainTimer? _liveHandoffRecoveryTimer;
    Task? _liveHandoffRecoveryWrite;

    /// <summary>
    /// Gets whether catch-up is handing over the observer's cursor to live delivery.
    /// </summary>
    internal bool HasLiveHandoff => _liveHandoffOwed is not null || _handingOffToLive is not null;

    static EventTypeSet WithRedaction(EventTypeSet eventTypes) => eventTypes.Contains(GlobalEventTypes.Redaction)
        ? eventTypes
        : EventTypeSet.From(eventTypes.Append(new EventType(GlobalEventTypes.Redaction, EventTypeGeneration.First)));

    static async Task<bool> ReachedLiveGapTail(
        IEventSequenceStorage sequence,
        LiveHandoff handoff,
        EventSequenceNumber next,
        EventSequenceNumber tail,
        EventTypeSet? eventTypes)
    {
        if (next > tail) return true;
        if (eventTypes is null) return false;

        // In a type-narrowed range the last row need not be the tail. Only accept a short read if there
        // really aren't more rows of these types within the sampled range.
        var remaining = await sequence.GetNextSequenceNumberGreaterOrEqualThan(next, eventTypes).WaitAsync(handoff.Deadline);
        return !remaining.IsActualValue || remaining > tail;
    }

    bool IsCleanForLiveHandoff(int concludingHandovers = 0) =>
        IsResumableState && HasLiveSubscriptionForHandoff() && HasNoConflictingRecovery(concludingHandovers) && HasNoLiveDelivery();

    bool HasLiveSubscriptionForHandoff() =>
        _liveHandoffRecoveryWrite is null && !_disposed && IsObserverLive() && KeyOwnsDefinition && !IsQuarantined &&
        !_subscriptionSetupFailed && _subscription.IsSubscribed;

    /// <summary>
    /// Checks ownership, allowing only the concluding callback to hold a handover before the claiming turn.
    /// </summary>
    /// <param name="concludingHandovers">The catch-up handovers the concluding callback itself still holds.</param>
    /// <returns>True when no other recovery or catch-up owns the observer.</returns>
    bool HasNoConflictingRecovery(int concludingHandovers) =>
        !_stateTransitionInProgress && !_isFastForwarding && !_resumingFromDormancy &&
        !_isPreparingCatchup && (!_walkingEveryPartition || _catchUpWalkConcluded) && _pendingCatchUpAcquisition is null &&
        _catchUpHandoversInFlight == concludingHandovers && _registeredCatchUpJob == JobId.NotSet && HasNoClaims &&
        _recoveriesInProgress == 0 && !_retryRecoveryAfterQuarantine && _pendingPartitionReplays.Count == 0;

    bool HasNoLiveDelivery() =>
        _liveHandOversInFlight == 0 && _liveDeliveriesInFlight == 0 && _pageFloor is null && _prefetchedPartitions.Count == 0;

    async Task<bool> TryOweLiveHandoff(int epoch, ObserverSubscription subscription)
    {
        var current = await GetCurrentState();
        var handoff = new LiveHandoff(epoch, subscription);
        if (!MatchesLiveHandoffOwner(handoff) || HasLiveHandoff || !IsCleanForLiveHandoff(concludingHandovers: 1)) return false;

        ResumeLiveDeliveryAfterWalk();
        _liveHandoffOwed = handoff;
        var subscribed = false;
        try
        {
            if (current is Observing observing)
            {
                // A transition to the current state is ignored. Retake the subscription without consulting the
                // queue's subscription snapshot; the lane may have spilled since the last entry to Observing.
                await observing.SubscribeForLiveDelivery(State, subscription);
            }
            else
            {
                await TransitionTo<Observing>();
            }

            subscribed = ReferenceEquals(_liveHandoffOwed ?? _handingOffToLive, handoff) && await GetCurrentState() is Observing;
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.LiveHandoffFailed(ex);
        }
        finally
        {
            if (!subscribed && ReferenceEquals(_liveHandoffOwed, handoff)) CancelLiveHandoff();
        }

        return subscribed;
    }

    /// <summary>
    /// Schedules the handoff after the accepted conclusion releases ownership, unless a live call claims it first.
    /// </summary>
    void ArmLiveHandoff()
    {
        if (_liveHandoffOwed is not { } owed || _liveHandoffTimer is not null) return;
        try
        {
            _liveHandoffTimer = this.RegisterGrainTimer(
                async cancellationToken =>
                {
                    if (!cancellationToken.IsCancellationRequested && ReferenceEquals(_liveHandoffOwed, owed))
                    {
                        await HandOffToLive(owed, hasLiveAdmission: false);
                    }
                },
                new GrainTimerCreationOptions { DueTime = TimeSpan.Zero, Period = Timeout.InfiniteTimeSpan });
        }
        catch
        {
            CancelLiveHandoff();
            throw;
        }
    }

    async Task BackfillBeforeLiveDelivery()
    {
        if (_liveHandoffRecoveryWrite is null && await TryClaimOwedLiveHandoff()) return;

        // The queue spills an unsuccessful delivery rather than acknowledging this batch across a gap.
        throw new InvalidOperationException("Live delivery could not take over from catch-up.");
    }

    async Task<bool> TryClaimOwedLiveHandoff() =>
        _liveHandoffOwed is not { } owed || await HandOffToLive(owed, hasLiveAdmission: true);

    async Task<bool> HandOffToLive(LiveHandoff handoff, bool hasLiveAdmission)
    {
        _handingOffToLive = handoff;
        _liveHandoffOwed = null;
        var settled = false;
        try
        {
            DisposeLiveHandoffTimer();
            using var deadline = new CancellationTokenSource(_liveHandoffTimeout, _clock);
            handoff.DeadlineSource = deadline;
            handoff.Deadline = deadline.Token;

            // A verified lane can get a turn while CaughtUp is still subscribing. Wait only for that
            // interleaving conclusion, not for the timer, which would need our non-interleaving turn.
            if (_catchUpHandoversSettled is { } conclusion) await conclusion.Task.WaitAsync(handoff.Deadline);
            if (IsCleanForLiveHandoff() && IsCurrentLiveHandoff(handoff))
            {
                settled = await DeliverLiveGap(handoff, hasLiveAdmission);
            }
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.LiveHandoffFailed(ex);
        }
        finally
        {
            if (ReferenceEquals(_handingOffToLive, handoff)) _handingOffToLive = null;
            handoff.DeadlineSource = null;
            handoff.Complete.TrySetResult();
        }

        // Partition recovery alone does not own the later runs in this gap.
        if (!settled && _liveHandoffRecoveryWrite is null) await RouteAfterLiveHandoff();
        return settled;
    }

    Task AwaitLiveHandoffPersistence(Task persistence, LiveHandoff? handoff) =>
        handoff is null ? persistence : AwaitPersistenceWithinHandoffDeadline(persistence, handoff);

    async Task AwaitPersistenceWithinHandoffDeadline(Task persistence, LiveHandoff handoff)
    {
        try
        {
            await persistence.WaitAsync(handoff.Deadline);
        }
        catch (OperationCanceledException) when (handoff.Deadline.IsCancellationRequested)
        {
            // The marker does not move the cursor, and settlement only publishes an acknowledged prefix.
            // Persistence keeps its existing locks. Defer routing until that task settles, rather than
            // racing it with a second snapshot or holding the handoff turn beyond its deadline.
            _liveHandoffRecoveryWrite = persistence;
            _liveHandoffRecoveryTimer = this.RegisterGrainTimer(
                cancellation => RecoverAfterLiveHandoffWrite(handoff, cancellation),
                new GrainTimerCreationOptions { DueTime = TimeSpan.Zero, Period = TimeSpan.FromSeconds(1), KeepAlive = true });
            throw;
        }
    }

    async Task RecoverAfterLiveHandoffWrite(LiveHandoff handoff, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested || _liveHandoffRecoveryWrite is not { IsCompleted: true } write) return;
        try
        {
            await write;
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.LiveHandoffFailed(ex);
        }
        finally
        {
            _liveHandoffRecoveryTimer?.Dispose();
            _liveHandoffRecoveryTimer = null;
            _liveHandoffRecoveryWrite = null;
        }

        if (HasWritableSnapshot && MatchesLiveHandoffOwner(handoff)) await RouteAfterLiveHandoff();
    }

    async Task RouteAfterLiveHandoff()
    {
        if (_disposed || !IsObserverLive() || !_subscription.IsSubscribed || await GetCurrentState() is not Observing) return;

        logger.LiveHandoffRouting(State.NextEventSequenceNumber);
        _catchUpBackoffUntil = default;
        await TransitionTo<Routing>();
    }

    async Task<bool> DeliverLiveGap(LiveHandoff handoff, bool hasLiveAdmission)
    {
        var start = State.NextEventSequenceNumber;
        var tail = await _eventSequence.GetTailSequenceNumber().WaitAsync(handoff.Deadline);
        if (!IsCurrentLiveHandoff(handoff)) return false;
        if (!tail.IsActualValue || start > tail) return true;

        var gap = await ReadLiveGap(handoff, start, tail);
        if (gap is null || !IsCurrentLiveHandoff(handoff)) return false;

        var runs = AppendedEventsQueue.SplitIntoRuns(gap);
        if (runs.Count > AppendedEventsQueue.MaxPartitionRunsPerLiveDispatch) return false;
        if (runs.Count == 0) return await FinishLiveGap(handoff, tail);

        // A Handle turn already holds the queue's permit. A timer must obtain its own, without waiting.
        var admission = hasLiveAdmission ? null : ServiceProvider.GetService<ILiveDeliveryAdmission>();
        if (admission?.TryEnter() == false) return false;
        try
        {
            if (!await DeliverLiveRuns(handoff, runs)) return false;
        }
        finally
        {
            admission?.Release();
        }

        return IsCurrentLiveHandoff(handoff) && await FinishLiveGap(handoff, tail);
    }

    async Task<bool> DeliverLiveRuns(LiveHandoff handoff, List<(EventSourceId Partition, AppendedEvent[] Events)> runs)
    {
        var maxPerCall = await configurationProvider.GetMaxEventsPerSubscriberCallForObserver(_observerKey, handoff.Subscription.SubscriberType).WaitAsync(handoff.Deadline);
        if (!IsCurrentLiveHandoff(handoff)) return false;

        // Settle consecutive runs one at a time. A page spanning partitions could advance the global cursor
        // beyond a run refused by admission or a failed partition before the refusal is known.
        for (var index = 0; index < runs.Count; index++)
        {
            var (partition, events) = runs[index];
            handoff.RemainingRuns = runs.Skip(index + 1);
            foreach (var chunk in maxPerCall > 0 ? events.Chunk(maxPerCall) : [events])
            {
                await HandleLiveRun(partition, chunk, handoff);
                if (!IsCurrentLiveHandoff(handoff) || Failures.HasFailedPartitions ||
                    State.NextEventSequenceNumber <= chunk[^1].Context.SequenceNumber)
                {
                    return false;
                }
            }
        }

        return true;
    }

    void HoldLaterLiveRuns(LiveHandoff handoff)
    {
        // A partition retry can report while routing is still acquiring observer-wide recovery. It
        // must not advance the shared cursor over another partition the handoff has not reached.
        foreach (var (source, events) in handoff.RemainingRuns)
        {
            var partition = (Key)source;
            var first = events[0].Context.SequenceNumber;
            var last = events[^1].Context.SequenceNumber;
            if (_heldBackDeliveries.TryGetValue(partition, out var held))
            {
                if (held.First < first) first = held.First;
                if (held.Last > last) last = held.Last;
            }

            _heldBackDeliveries[partition] = (first, last);
            _heldBackLedgerVersion++;
        }
    }

    async Task<bool> FinishLiveGap(LiveHandoff handoff, EventSequenceNumber tail)
    {
        // The complete range was scanned, including any trailing events outside the subscription's filters.
        if (State.NextEventSequenceNumber <= tail)
        {
            State = State with { NextEventSequenceNumber = tail.Next(), TailEventSequenceNumber = TailAfter(tail) };
            await AwaitLiveHandoffPersistence(WriteStateAsync(), handoff);
        }

        return IsCurrentLiveHandoff(handoff);
    }

    async Task<List<AppendedEvent>?> ReadLiveGap(LiveHandoff handoff, EventSequenceNumber start, EventSequenceNumber tail)
    {
        var sequence = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).GetEventSequence(_observerKey.EventSequenceId);
        var allEventTypes = State.SubscribesToAllEvents;
        var deliveryTypes = allEventTypes ? EventTypeSet.Empty : EventTypeSet.From(Definition.EventTypes);
        var readTypes = allEventTypes ? null : WithRedaction(deliveryTypes);
        var events = await ReadLiveGapRows(sequence, handoff, start, tail, readTypes);
        if (events is null || !IsCurrentLiveHandoff(handoff)) return null;

        var next = events.Count == 0 ? start : events[^1].Context.SequenceNumber.Next();
        if (!await ReachedLiveGapTail(sequence, handoff, next, tail, readTypes)) return null;
        if (!IsCurrentLiveHandoff(handoff)) return null;

        var subscription = new AppendedEventsQueueObserverSubscription(_observerKey, deliveryTypes, handoff.Subscription.Filters, allEventTypes);
        return [.. AppendedEventsQueue.SelectForSubscription(events, subscription)];
    }

    async Task<List<AppendedEvent>?> ReadLiveGapRows(
        IEventSequenceStorage sequence,
        LiveHandoff handoff,
        EventSequenceNumber start,
        EventSequenceNumber tail,
        EventTypeSet? eventTypes)
    {
        using var cursor = await sequence.GetRange(start, tail, eventTypes: eventTypes, cancellationToken: handoff.Deadline).WaitAsync(handoff.Deadline);
        if (!IsCurrentLiveHandoff(handoff)) return null;

        var events = new List<AppendedEvent>();
        while (await cursor.MoveNext().WaitAsync(handoff.Deadline))
        {
            if (!IsCurrentLiveHandoff(handoff)) return null;
            events.AddRange(cursor.Current);
            if (events.Count > _dormantResumeMaxEvents) return null;
        }

        return events;
    }

    bool IsCurrentLiveHandoff(LiveHandoff handoff) => !handoff.Deadline.IsCancellationRequested && OwnsLiveHandoff(handoff);

    bool OwnsLiveHandoff(LiveHandoff handoff) =>
        !_disposed && IsObserverLive() && !IsQuarantined &&
        MatchesLiveHandoffOwner(handoff) && ReferenceEquals(_handingOffToLive, handoff) &&
        State.RunningState == ObserverRunningState.Active;

    bool MatchesLiveHandoffOwner(LiveHandoff handoff) =>
        _catchUpOwnershipEpoch == handoff.Epoch && ReferenceEquals(_subscription, handoff.Subscription);

    void DisposeLiveHandoffTimer()
    {
        _liveHandoffTimer?.Dispose();
        _liveHandoffTimer = null;
    }

    void CancelLiveHandoff()
    {
        DisposeLiveHandoffTimer();
        _liveHandoffOwed?.Complete.TrySetResult();
        _liveHandoffOwed = null;
        var running = _handingOffToLive;
        _handingOffToLive = null;
        running?.DeadlineSource?.Cancel();
        running?.Complete.TrySetResult();
    }

    sealed record LiveHandoff(int Epoch, ObserverSubscription Subscription)
    {
        public TaskCompletionSource Complete { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationToken Deadline { get; set; }

        public IEnumerable<(EventSourceId Partition, AppendedEvent[] Events)> RemainingRuns { get; set; } = [];

        public CancellationTokenSource? DeadlineSource { get; set; }
    }
}
