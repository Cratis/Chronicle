// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Partial for the part of waking from dormancy that can reach a job, which has to wait until the observer is activated.
/// </content>
/// <remarks>
/// A job asks its observer whether it is subscribed before it starts or resumes, and a call to an observer that is still
/// activating waits for the activation. An activation that waits for the job would therefore wait for itself (#7043).
/// </remarks>
public partial class Observer
{
    OwedWake? _owedWake;
    IGrainTimer? _owedWakeTimer;

    /// <summary>
    /// Whether the cursor was moved back in memory by the resume and storage has not confirmed it yet.
    /// </summary>
    bool _dormantRewindUnconfirmed;
    bool _dormantGapInterrupted;

    enum OwedWakeWork
    {
        Route = 0,
        Promote = 1
    }

    bool OwesRouting => _owedWake?.Work == OwedWakeWork.Route;

    bool OwesPromotion => _owedWake?.Work == OwedWakeWork.Promote;

    bool CannotFinishWake => IsRetired || _removed || !_observerExists || IsQuarantined || State.IsReplaying;

    /// <summary>
    /// Leaves routing the woken observer to the turn after the activation.
    /// </summary>
    /// <remarks>
    /// Live events are held back as they are while a catch-up is being prepared: they stay in the log after the cursor, which has
    /// not moved, and routing reads from there.
    /// </remarks>
    void OweRouting()
    {
        HoldLiveEventsUntilRouted();
        _owedWake = new(OwedWakeWork.Route, WasHeldByClient: false);
        ArmOwedWake();
    }

    /// <summary>
    /// Leaves handing the observer to a standby, or unsubscribing it, to the turn after the activation.
    /// </summary>
    /// <param name="wasHeldByClient">Whether the subscription that ends was held by a client until now.</param>
    void OwePromotion(bool wasHeldByClient)
    {
        _owedWake = new(OwedWakeWork.Promote, wasHeldByClient);
        ArmOwedWake();
    }

    /// <summary>
    /// Ends the subscription of a client that was found gone while the gap was being delivered; a standby takes over after the activation.
    /// </summary>
    void LeaveDepartedClientWhileWaking()
    {
        var wasHeldByClient = IsHeldByClient;

        // The record names the standbys, so storage keeps it until one of them takes over; a restart before that finds them again.
        _durableSubscriptionStance = DurableSubscriptionStance.Preserve;
        _subscription = ObserverSubscription.Unsubscribed;
        InvalidateLagGauge();
        OwePromotion(wasHeldByClient);
    }

    void HoldLiveEventsUntilRouted()
    {
        _isPreparingCatchup = true;
        _preparingCatchUpFrom = null;
        _preparingCatchUpHandedOver = false;
        InvalidateLagGauge();
    }

    /// <summary>
    /// Schedules the owed work in a turn of its own; does nothing when nothing is owed or the turn is already scheduled.
    /// </summary>
    void ArmOwedWake()
    {
        if (_owedWake is not { } owed || _owedWakeTimer is not null) return;
        _owedWakeTimer = this.RegisterGrainTimer(
            async cancellationToken =>
            {
                if (!cancellationToken.IsCancellationRequested && ReferenceEquals(_owedWake, owed))
                {
                    await FinishOwedWake(owed);
                }
            },
            new GrainTimerCreationOptions { DueTime = TimeSpan.Zero, Period = Timeout.InfiniteTimeSpan });
    }

    async Task FinishOwedWake(OwedWake owed)
    {
        DisposeOwedWakeTimer();
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        if (CannotFinishWake || (owed.Work == OwedWakeWork.Route && !_subscription.IsSubscribed))
        {
            ReleaseOwedWake();
            return;
        }

        if (owed.Work == OwedWakeWork.Route)
        {
            await RouteAfterWake();
        }
        else
        {
            await PromoteAfterWake(owed);
        }
    }

    async Task RouteAfterWake()
    {
        _owedWake = null;
        try
        {
            // Nothing is awaited between lowering the flag and starting the transition, so no event is refused after routing has read the tail.
            _isPreparingCatchup = false;
            NotePreparationEnded();
            await TransitionTo<Routing>();
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // The watchdog routes an observer that is left preparing a catch-up nobody runs.
            logger.RoutingAfterWakeFailed(ex);
            HoldLiveEventsUntilRouted();
            return;
        }

        try
        {
            // A range held back before the observer was released has no owner when routing found nothing to catch up with.
            await RepairMissedDeliveries();
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.RepairingHeldBackAfterWakeFailed(ex);
        }
    }

    async Task PromoteAfterWake(OwedWake owed)
    {
        try
        {
            // A client that subscribed since has already taken the observer over.
            if (!_subscription.IsSubscribed)
            {
                await PromoteSupersededRegistrationOrUnsubscribe();
                if (!_subscription.IsSubscribed && owed.WasHeldByClient) await RecordSeenByClient(force: true);
            }

            if (ReferenceEquals(_owedWake, owed)) _owedWake = null;
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // Still owed: the watchdog schedules it again.
            logger.PromotingAfterWakeFailed(ex);
            _owedWake ??= owed;
        }
    }

    /// <summary>
    /// Clears the owed routing because a catch-up is taking over what it was going to find, including the hold on live events.
    /// </summary>
    void TakeOverOwedRouting()
    {
        if (!OwesRouting) return;
        _owedWake = null;
        DisposeOwedWakeTimer();
    }

    /// <summary>
    /// Drops the owed work, and the hold on live events that belongs to it.
    /// </summary>
    void ReleaseOwedWake()
    {
        var owedRouting = OwesRouting;
        _owedWake = null;
        DisposeOwedWakeTimer();
        if (!owedRouting || !_isPreparingCatchup) return;

        _isPreparingCatchup = false;
        NotePreparationEnded();
        InvalidateLagGauge();
    }

    void DisposeOwedWakeTimer()
    {
        _owedWakeTimer?.Dispose();
        _owedWakeTimer = null;
    }

    /// <summary>
    /// Clears the in-flight markers of deliveries that ended because the client left while the gap was being delivered.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The observer had none before it was dormant, and the cursor did not pass what was not delivered, so whoever takes over reads it.
    /// </remarks>
    async Task ForgetInFlightOfDepartedClient()
    {
        if (State.InFlightPartitions.Count == 0) return;
        State = State with { InFlightPartitions = new HashSet<Concepts.Keys.Key>() };
        await WriteStateAsync();
    }

    /// <summary>
    /// Moves the cursor back to the first event a delivery missed while the observer resumes, instead of starting a job for it.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The position must be in storage before the activation ends, or a restart would resume beyond an event that was not delivered.
    /// </remarks>
    async Task RewindInterruptedDormantResume()
    {
        if (_missedDeliveries.Count == 0) return;
        _dormantGapInterrupted = true;
        _dormantRewindUnconfirmed = true;
        RewindCursorTo(_missedDeliveries.Values.Min()!);
        var cursor = State.NextEventSequenceNumber;
        await WriteStateAsync();
        _dormantRewindUnconfirmed = false;

        // The cursor owns the range now; a job for the partition as well would deliver it twice.
        // A failed partition is left out of a catch-up, so an event before its retry is not covered by the cursor.
        foreach (var partition in _missedDeliveries.Where(_ => _.Value >= cursor).Select(_ => _.Key).ToArray())
        {
            if (TryGetDiscardBeforeRetry(partition, out _, out _)) continue;
            _missedDeliveries.Remove(partition);
            if (_discardNoticeFirsts.TryGetValue(partition, out var noticed) && noticed >= cursor) ForgetDiscardNotice(partition);
        }
    }

    sealed record OwedWake(OwedWakeWork Work, bool WasHeldByClient);
}
