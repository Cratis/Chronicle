// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.StateMachines;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Keeps the positions, in-flight partitions and handled-event totals recorded while a state transition is awaiting.
/// </content>
/// <remarks>
/// The state machine replaces <see cref="ObserverState"/> with whatever a state's <c language="csharp">OnEnter</c> or <c language="csharp">OnLeave</c>
/// returns, and those derive their result from the snapshot they were handed before awaiting. Handling, handled-count
/// flushes and partition replays run while such a hook awaits - a transition started by an interleaving catch-up
/// report does not block them - so without this every in-flight marker cleared and every handled count added in that
/// window is overwritten by the snapshot. The marker then stays persisted for good and the totals fall short (#4972).
/// Position ownership is resolved per field, recovery relinquishes markers by set difference, and replay owns its reset.
/// </remarks>
public partial class Observer
{
    ObserverState? _stateHandedToTransitionHook;
    ObserverState? _stateRecordedDuringTransitionHook;

    /// <summary>
    /// Whether a state transition has started leaving a state and not yet finished entering the next one.
    /// </summary>
    /// <remarks>
    /// Set when leaving starts and cleared once entering has completed. A hook that throws leaves it set until the next
    /// transition completes, which only makes the fast handover fall back to the full subscribe.
    /// </remarks>
    bool _stateTransitionInProgress;

    /// <summary>
    /// Whether the replay state is being entered and its start has not failed.
    /// </summary>
    /// <remarks>
    /// A start that throws leaves the running state as replaying although nothing replays, so the running state alone can not tell.
    /// </remarks>
    bool _replayStartInFlight;
    bool _leavingState;
    TaskCompletionSource? _stateLeaveCompletion;
    TaskCompletionSource? _failedStateLeave;
    bool _recoverSubscriptionAfterLeaving;
    IGrainTimer? _subscriptionRecoveryAfterLeaveTimer;

    /// <summary>
    /// Ends a replay start that threw, so the observer does not count as replaying when nothing replays it.
    /// </summary>
    internal void ReplayStartFailed() => _replayStartInFlight = false;

    /// <summary>
    /// Ends a failed leave and schedules any owed recovery after Choreography has unwound the transition.
    /// </summary>
    internal void StateLeaveFailed()
    {
        _leavingState = false;
        _failedStateLeave = _stateLeaveCompletion;
        CompleteStateLeave();
        if (!_recoverSubscriptionAfterLeaving) return;

        _subscriptionRecoveryAfterLeaveTimer?.Dispose();
        _subscriptionRecoveryAfterLeaveTimer = this.RegisterGrainTimer(
            RecoverSubscriptionAfterFailedLeave,
            new GrainTimerCreationOptions { DueTime = TimeSpan.Zero, Period = Timeout.InfiniteTimeSpan });
    }

    /// <inheritdoc/>
    protected override Task OnBeforeLeavingState(IState<ObserverState> state)
    {
        _stateTransitionInProgress = true;
        _leavingState = true;
        _failedStateLeave = null;

        // Release waiters of a leave that never reached entering; they wait again for this one.
        CompleteStateLeave();
        _stateLeaveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        BeginTransitionHook();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    protected override Task OnAfterLeavingState(IState<ObserverState> state)
    {
        _leavingState = false;
        KeepWhatWasRecordedDuringTransitionHook();
        return Task.CompletedTask;
    }

    void CompleteStateLeave()
    {
        var completion = _stateLeaveCompletion;
        _stateLeaveCompletion = null;
        completion?.SetResult();
    }

    async Task DisconnectAfterStateLeave()
    {
        const int maxFailedLeaveRetries = 3;
        for (var retries = 0; ; retries++)
        {
            // A catch-up report can interleave with PauseJobs and start leaving. Choreography refuses transitions
            // during a leave, so wait for each outstanding leave before asking to disconnect.
            while (_stateLeaveCompletion is { } leave)
            {
                await leave.Task;
            }

            var failedLeave = _failedStateLeave;
            try
            {
                await TransitionTo<Disconnected>();
                return;
            }
            catch (TransitioningDuringOnLeaveIsNotSupported) when (failedLeave is not null && failedLeave == _failedStateLeave && retries < maxFailedLeaveRetries)
            {
                // The failed hook signalled its waiter before Choreography unwound the transition.
                await Task.Yield();
            }
        }
    }

    Task RecoverSubscriptionAfterFailedLeave(CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return Task.CompletedTask;

        // Disposing the one-shot timer cancels its callback token, so check cancellation before disposal.
        _subscriptionRecoveryAfterLeaveTimer?.Dispose();
        _subscriptionRecoveryAfterLeaveTimer = null;
        return RecoverSubscriptionAfterLeaving();
    }

    async Task RecoverSubscriptionAfterLeaving()
    {
        var recover = _recoverSubscriptionAfterLeaving && _subscription.IsSubscribed;
        _recoverSubscriptionAfterLeaving = false;
        if (!recover) return;

        try
        {
            await RecoverAfterSubscribing(leavesQuarantine: false);
        }
        catch
        {
            // The callers that deferred this recovery already reported the subscription as established, so a failure here
            // must say it is not, or the keeper, restoration and recovery never retry it.
            _subscriptionSetupFailed = true;
            throw;
        }
    }

    /// <summary>
    /// Remembers the state a transition hook is about to be handed.
    /// </summary>
    /// <remarks>
    /// The hook reads <see cref="ObserverState"/> from the state machine's continuation after <c language="csharp">_alertMutationLock</c>,
    /// so the snapshot taken here is the one it is handed only while that continuation runs inline; nothing else is awaited
    /// between this and the hook reading it.
    /// </remarks>
    void BeginTransitionHook()
    {
        _stateHandedToTransitionHook = State;
        _stateRecordedDuringTransitionHook = null;
    }

    /// <summary>
    /// Notes that positions, in-flight partitions or handled-event totals changed during an awaiting transition hook.
    /// </summary>
    void RecordedHandlingState()
    {
        if (_stateHandedToTransitionHook is not null)
        {
            _stateRecordedDuringTransitionHook = State;
        }
    }

    /// <summary>
    /// Carries what handling recorded during a transition hook over to the state the hook returned.
    /// </summary>
    /// <remarks>
    /// A field the hook itself changed - such as the totals a replay resets - is the hook's to decide and is kept.
    /// </remarks>
    void KeepWhatWasRecordedDuringTransitionHook()
    {
        var handed = _stateHandedToTransitionHook;
        var recorded = _stateRecordedDuringTransitionHook;
        _stateHandedToTransitionHook = null;
        _stateRecordedDuringTransitionHook = null;

        // Failures are authoritative: recovery can record progress before removing the failed partition, and
        // count-only changes need not record handling progress at all. Never retain a hook's snapshot count.
        State = State with { FailedPartitionCount = Failures.Partitions.Count() };

        // The ledger is authoritative for claims, as it is for every state write: a claim granted while the hook waited is
        // not in the snapshot the hook returned, and the job it was granted to would be started without it (#7007).
        GuardShadowClaims(() =>
        {
            // Routing releases a replay hold without a claim at once. A hold whose claim was lost must be settled instead.
            if (!_claimsTrusted) _shadowClaims.ClaimUnclaimedReplays(State.ReplayingPartitions, ShadowResumePosition());
            var (claims, wide, revision) = _shadowClaims.Snapshot();
            State = State with { PartitionClaims = claims, ObserverWideClaim = wide, OwnershipRevision = revision };
        });
        RefreshPageWriteLimit();
        if (handed is null || recorded is null)
        {
            return;
        }

        State = ObserverTransitionStateMerge.Merge(handed, recorded, State);
    }
}
