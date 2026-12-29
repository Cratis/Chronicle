// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.States;

/// <summary>
/// Represents the subscribing state of an observer.
/// </summary>
/// <param name="observerKey">The <see cref="ObserverKey"/> for the observer.</param>
/// <param name="definitionState"><see cref="IPersistentState{ObserverDefinition}"/> for the observer's definition.</param>
/// <param name="eventSequence"><see cref="IEventSequence"/> provider.</param>
/// <param name="storage"><see cref="IStorage"/> used to find out whether catching up would have any work to do.</param>
/// <param name="holdsVersion">Provides the observer's partition holds version, which changes whenever a catch-up or replay hold is gained or lost.</param>
/// <param name="logger">Logger for logging.</param>
/// <param name="handOverOwnerlessReplays">Takes over the claimed replay holds no job owns; without it they are released.</param>
public class Routing(
    ObserverKey observerKey,
    IPersistentState<ObserverDefinition> definitionState,
    IEventSequence eventSequence,
    IStorage storage,
    Func<int> holdsVersion,
    ILogger<Routing> logger,
    Action<Key[]>? handOverOwnerlessReplays = null) : BaseObserverState
{
    const int MaxHoldLookupAttempts = 3;

    ObserverSubscription _subscription = ObserverSubscription.Unsubscribed;
    EventSequenceNumber _tailEventSequenceNumber = EventSequenceNumber.Unavailable;
    EventSequenceNumber _nextUnhandledEventSequenceNumber = EventSequenceNumber.Unavailable;

    /// <inheritdoc/>
    public override ObserverRunningState RunningState => ObserverRunningState.Unknown;

    /// <summary>
    /// Gets whether routing is waiting for the watchdog to retry a failed event lookup.
    /// </summary>
    internal bool NextEventLookupFailed { get; private set; }

    /// <summary>
    /// Gets an optional check for a partition replay start that is preparing or awaiting job-store confirmation.
    /// </summary>
    internal Func<Key, bool>? ReplayStartOwnsHold { get; init; }

    /// <summary>
    /// Gets whether the last routing pass ended because looking up the events threw.
    /// </summary>
    internal bool EventLookupThrew { get; private set; }

    /// <inheritdoc/>
    protected override IImmutableList<Type> AllowedTransitions => new[]
    {
        typeof(Routing),
        typeof(Disconnected),
        typeof(Replay),
        typeof(Observing),
        typeof(CatchingUpInFlight),

        // A quarantine requested while routing is queued and wins over routing's own next state.
        typeof(QuarantinedObserver)
    }.ToImmutableList();

    /// <inheritdoc/>
    public override async Task<ObserverState> OnEnter(ObserverState state)
    {
        using var logScope = logger.BeginRoutingScope(state.Identifier, observerKey);

        // An in-flight routing pass owns its lookup; only a completed failure owes a watchdog retry.
        NextEventLookupFailed = false;
        EventLookupThrew = false;
        _subscription = await Observer.GetSubscription();

        logger.Entering();

        if (state.AlertDisposition == AlertDisposition.Retired)
        {
            await StateMachine.TransitionTo<Disconnected>();
            return state;
        }

        if (StateMachine is Observer observer)
        {
            var recovered = await observer.RecoverTerminalCatchUp();
            _subscription = await Observer.GetSubscription();
            if (!recovered)
            {
                NextEventLookupFailed = _subscription.IsSubscribed;
                if (!_subscription.IsSubscribed) await StateMachine.TransitionTo<Disconnected>();
                return observer.CurrentObserverState;
            }

            state = observer.CurrentObserverState;
            if (observer.IsBackingOffIncompleteCatchUp || observer.TakeRecoveredCatchUpSettlement())
            {
                await StateMachine.TransitionTo<Observing>();
                return state;
            }
        }

        _tailEventSequenceNumber = await LookUp(eventSequence.GetTailSequenceNumber);
        if (_tailEventSequenceNumber.IsActualValue && (!state.TailEventSequenceNumber.IsActualValue || state.TailEventSequenceNumber < _tailEventSequenceNumber))
        {
            state = state with { TailEventSequenceNumber = _tailEventSequenceNumber };
        }

        // First-time subscription after state reset: start from beginning so existing events are not skipped.
        // NextEventSequenceNumber is Unavailable when the observer grain reloaded state from an empty DB.
        // When the event log is also empty, we still need to prime NextEventSequenceNumber to First so that
        // Handle() does not discard the very first event (sequence 0 >= ulong.MaxValue is false, so the
        // event would be silently dropped if we left the value as Unavailable).
        state = await FindNextUnhandledEvent(state);
        if (NextEventLookupFailed)
        {
            return state;
        }

        logger.TailEventSequenceNumbers(_tailEventSequenceNumber, _nextUnhandledEventSequenceNumber);

        // A partition's own outstanding job keeps its hold, including while draining (#5379).
        // The observer settles ownerless catch-up holds outside this turn (#7054); other ownerless holds are released.
        state = await KeepOwnedPartitionHolds(state);

        return await EvaluateState(state);
    }

    /// <inheritdoc/>
    protected override Task<ObserverState> Leave(ObserverState state)
    {
        if (_subscription.IsSubscribed)
        {
            definitionState.State = definitionState.State with
            {
                EventTypes = _subscription.EventTypes,
            };
        }

        return base.Leave(state);
    }

    async Task<ObserverState> KeepOwnedPartitionHolds(ObserverState state)
    {
        if (state.CatchingUpPartitions.Count == 0 && state.ReplayingPartitions.Count == 0) return state;

        for (var attempt = 0; attempt < MaxHoldLookupAttempts; attempt++)
        {
            var catchingUp = state.CatchingUpPartitions.ToArray();
            var replaying = state.ReplayingPartitions.ToArray();
            var heldCount = catchingUp.Length + replaying.Length;
            var version = holdsVersion();
            try
            {
                var result = await storage.GetEventStore(observerKey.EventStore).GetNamespace(observerKey.Namespace).Jobs.GetOutstandingJobs();
                if (!result.TryGetResult(out var jobs))
                {
                    logger.KeepingPartitionHoldsJobLookupFailed(heldCount);
                    (StateMachine as Observer)?.RememberUnresolvedCatchUps(state);
                    return state;
                }

                // A hold released and re-acquired during the lookup is not covered by it; look again.
                if (version != holdsVersion()) continue;

                ReleaseOwnerlessHolds(state, catchingUp, replaying, jobs);
                return state;
            }
            catch (Exception)
            {
                logger.KeepingPartitionHoldsJobLookupFailed(heldCount);
                (StateMachine as Observer)?.RememberUnresolvedCatchUps(state);
                return state;
            }
        }

        logger.KeepingPartitionHoldsChangedDuringLookup(state.CatchingUpPartitions.Count + state.ReplayingPartitions.Count);
        (StateMachine as Observer)?.RememberUnresolvedCatchUps(state);
        return state;
    }

    void ReleaseOwnerlessHolds(ObserverState state, Key[] catchingUp, Key[] replaying, IImmutableList<JobState> jobs)
    {
        var heldCount = catchingUp.Length + replaying.Length;
        var now = DateTimeOffset.UtcNow;
        var ownedCatchUp = jobs.PartitionsHeldBy<CatchUpObserverPartitionRequest>(observerKey, now, state);

        // The observer-wide catch-up holds the partitions it registered while it is outstanding, including across a
        // reactivation that routes the observer before the job resumes its steps (#5406).
        ownedCatchUp.UnionWith(jobs.PartitionsHeldByObserverCatchUp(observerKey, now, state));
        var ownedReplay = jobs.PartitionsHeldBy<ReplayObserverPartitionRequest>(observerKey, now, state);
        var ownerlessCatchUp = catchingUp.Where(partition => !ownedCatchUp.Contains(partition)).ToArray();

        // Routing's outstanding-only listing cannot settle preparation or a lost start answer, even for an unstamped replay.
        var ownerlessReplay = replaying.Where(partition =>
            !ownedReplay.Contains(partition) && ReplayStartOwnsHold?.Invoke(partition) != true).ToArray();

        // A replay whose claim says from where it holds the partition is not released blindly: it keeps its marker
        // and the observer settles it outside this turn.
        var claimed = ownerlessReplay.Where(partition =>
            handOverOwnerlessReplays is not null &&
            (state.PartitionClaims ?? []).Any(claim => claim.Partition == partition && claim.Holder == ClaimHolderKind.PartitionReplay)).ToArray();
        var takenOver = (StateMachine as Observer)?.TakeOverOwnerlessCatchUps(state, ownerlessCatchUp) ?? [];
        var releasedCatchUp = ownerlessCatchUp.Except(takenOver).Count(state.CatchingUpPartitions.Remove);
        var released = releasedCatchUp + ownerlessReplay.Except(claimed).Count(state.ReplayingPartitions.Remove);
        if (claimed.Length > 0) handOverOwnerlessReplays!(claimed);
        if (releasedCatchUp > 0) (StateMachine as Observer)?.QueueRecoveriesReleasedByCatchUp();

        if (released > 0) logger.ReleasedPartitionHolds(released);
        if (heldCount > released) logger.KeptOwnedPartitionHolds(heldCount - released);
    }

    async Task<ObserverState> FindNextUnhandledEvent(ObserverState state)
    {
        var nextEventSequenceNumber = FirstPositionToLookFrom(state);
        var getNextToHandleResult = await LookUp(() => eventSequence.GetNextSequenceNumberGreaterOrEqualTo(nextEventSequenceNumber, _subscription.EventTypes.ToList()));
        _nextUnhandledEventSequenceNumber = getNextToHandleResult.Match(
            eventSequenceNumber => eventSequenceNumber,
            error => OnNextEventLookupError(nextEventSequenceNumber, error));

        return NextEventLookupFailed ? state : state with { NextEventSequenceNumber = nextEventSequenceNumber };
    }

    async Task<TResult> LookUp<TResult>(Func<Task<TResult>> lookup)
    {
        try
        {
            return await lookup();
        }
        catch
        {
            // The caller sees the failure, and the observer stays in routing until the watchdog routes it again.
            EventLookupThrew = true;
            throw;
        }
    }

    EventSequenceNumber FirstPositionToLookFrom(ObserverState state) =>
        state.NextEventSequenceNumber.IsActualValue ? state.NextEventSequenceNumber : EventSequenceNumber.First;

    EventSequenceNumber OnNextEventLookupError(EventSequenceNumber nextEventSequenceNumber, GetSequenceNumberError error)
    {
        NextEventLookupFailed = error != GetSequenceNumberError.NotFound;
        if (NextEventLookupFailed)
        {
            logger.NextEventLookupFailed(nextEventSequenceNumber, error);
        }

        return EventSequenceNumber.Unavailable;
    }

    async Task<ObserverState> EvaluateState(ObserverState state)
    {
        if (!_subscription.IsSubscribed)
        {
            logger.NotSubscribed();
            await StateMachine.TransitionTo<Disconnected>();
            return state;
        }

        // An observer subscribed to all events has no fixed event type list on its subscription by design -
        // the whole point is that it also covers event types that do not exist yet - so an empty list there is
        // not a reason to disconnect it the way it would be for an ordinary, explicitly-typed subscription.
        if (_subscription.EventTypes.Count == 0 && !state.SubscribesToAllEvents)
        {
            logger.NoEventTypes();
            await StateMachine.TransitionTo<Disconnected>();
            return state;
        }

        // Like catch-up, a pending replay waits for a valid subscription before starting work.
        if (state.IsReplaying)
        {
            await StateMachine.TransitionTo<Replay>();
            return state;
        }

        // An observer waking from a durable subscription stands at its persisted cursor. It must not skip to the tail, which would
        // pass the events appended while it was dormant, and it must not start a catch-up job for them: it takes the queue
        // subscription by entering Observing and then reads from its cursor to the tail itself, falling back to this routing
        // (without the flag) when that is not clean.
        if (StateMachine is Observer observer && (observer.IsResumingFromDormancy || observer.IsBackingOffIncompleteCatchUp || await observer.HasOutstandingCatchUpWalk()))
        {
            await StateMachine.TransitionTo<Observing>();
            return state;
        }

        if (CanFastForward(state))
        {
            logger.FastForwarding();
            state = state with { NextEventSequenceNumber = _tailEventSequenceNumber.Next() };
            return await EvaluateState(state);
        }
        if (IsFallingBehind(state) && await HasCatchUpWork(state))
        {
            logger.CatchingUp();
            await Observer.CatchUp();
            await StateMachine.TransitionTo<Observing>();
        }
        else
        {
            logger.Observing();

            // Routing releases only a walk that concluded, not a resumed walk that still owns delivery.
            (StateMachine as Observer)?.ResumeLiveDeliveryAfterWalk();
            if (_tailEventSequenceNumber.IsActualValue)
            {
                state = state with
                {
                    NextEventSequenceNumber = _tailEventSequenceNumber.Next()
                };
            }

            await StateMachine.TransitionTo<Observing>();
        }

        return state;
    }

    /// <summary>
    /// Decides whether a catch-up would have anything to handle.
    /// </summary>
    /// <remarks>
    /// Events of a partition being replayed are left to the catch-up that follows its replay.
    /// Events of failed partitions are owned by their retry jobs and a catch-up skips them, exactly as
    /// <see cref="Observing.OnEnter"/> stays quiet while the observer has failed partitions. Treating them as
    /// falling behind produces a catch-up with zero work that completes without moving the observer, which
    /// routes again to the same verdict without end. When the key index cannot tell, catch-up is assumed to have work.
    /// </remarks>
    /// <param name="state">The current <see cref="ObserverState"/>.</param>
    /// <returns>True if catching up has events to handle, false otherwise.</returns>
    async Task<bool> HasCatchUpWork(ObserverState state)
    {
        try
        {
            var failedPartitions = (await Observer.GetFailedPartitionKeys()).ToHashSet();
            if (failedPartitions.Count == 0 && state.ReplayingPartitions.Count == 0)
            {
                return true;
            }

            // Subscribed, the events delivered are of the subscription's types, so the lookup uses those, as the catch-up does.
            var readerScope = _subscription.IsSubscribed
                ? ObserverReaderScope.For(state.SubscribesToAllEvents, _subscription.EventTypes)
                : ObserverReaderScope.For(state.SubscribesToAllEvents, definitionState.State.EventTypes);
            if (await HealthyPartitions.HaveEventsFrom(state.NextEventSequenceNumber, Observer, storage, observerKey, readerScope, state.ReplayingPartitions))
            {
                return true;
            }

            logger.OnlyFailedPartitionsBehind();
            return false;
        }
        catch (Exception ex)
        {
            logger.CouldNotDetermineCatchUpWork(ex);
            return true;
        }
    }

    /// <summary>
    /// Decides whether the observer can move its position past the tail without catching up.
    /// </summary>
    /// <remarks>
    /// Only proven absence of an event of the observer's types at or after its position allows that. The last handled
    /// event is the furthest event any partition handled, not a position below which everything was handled: a partition
    /// job, or a catch-up round reporting while a live batch is in progress, moves it ahead of the position while events
    /// of other partitions in between are still unhandled. Fast-forwarding on it silently skipped those events.
    /// </remarks>
    /// <param name="state">The current <see cref="ObserverState"/>.</param>
    /// <returns>True if nothing is left to handle between the position and the tail, false otherwise.</returns>
    bool CanFastForward(ObserverState state) =>
        IsFallingBehind(state) &&
        !_nextUnhandledEventSequenceNumber.IsActualValue;

    bool IsFallingBehind(ObserverState state) =>
        state.NextEventSequenceNumber.IsActualValue &&
        _tailEventSequenceNumber.IsActualValue &&
        state.NextEventSequenceNumber <= _tailEventSequenceNumber;
}
