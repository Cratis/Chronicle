// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.States;

/// <summary>
/// Represents the quarantined state of an observer.
/// </summary>
/// <param name="observerKey">The <see cref="ObserverKey"/> for the observer.</param>
/// <param name="logger">Logger for logging.</param>
public class QuarantinedObserver(
    ObserverKey observerKey,
    ILogger<QuarantinedObserver> logger) : BaseObserverState
{
    bool _leavingForSubscription;
    bool _leavingToRouting;

    /// <inheritdoc/>
    public override ObserverRunningState RunningState => ObserverRunningState.Quarantined;

    /// <inheritdoc/>
    /// <remarks>
    /// Only an explicit leave admits <see cref="Routing"/> or <see cref="Disconnected"/>.
    /// A request queued behind quarantine, such as rerouting or unsubscribing, cannot end it.
    /// </remarks>
    protected override IImmutableList<Type> AllowedTransitions => (_leavingForSubscription, _leavingToRouting) switch
    {
        (true, _) => [typeof(Routing), typeof(Disconnected)],
        (_, true) => [typeof(Routing)],
        _ => []
    };

    /// <inheritdoc/>
    public override async Task<ObserverState> OnEnter(ObserverState state)
    {
        using var scope = logger.BeginScope(new
        {
            state.Identifier,
            observerKey.EventStore,
            observerKey.Namespace,
            observerKey.EventSequenceId
        });
        logger.ObserverQuarantined();

        var observer = (Observer)Observer;

        // OnEnter also runs when a quarantined observer is activated again, which resumes the quarantine rather than
        // starting one. The observer knows which of the two this is and only counts a quarantine that starts.
        observer.RecordObserverQuarantined();
        await observer.RemoveFailedPartitionReminders();
        await observer.StopAllRetryFailedPartitionJobs();

        // Reporting is scheduled only after the state machine persists the settled quarantine.
        // Interleaved recovery callbacks may have advanced source metadata while jobs were stopping.
        return observer.CurrentObserverState;
    }

    /// <summary>
    /// Leaves the quarantine for a subscription by moving to <see cref="Disconnected"/>, the state an observer is in
    /// when its client connects. Unlike <see cref="Routing"/>, entering it changes nothing but the running state, so
    /// replay, the partitions catching up and the failed partitions are left as they are for the subscription to
    /// handle the way it does for any other observer.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    internal async Task LeaveForSubscription()
    {
        _leavingForSubscription = true;
        try
        {
            await StateMachine.TransitionTo<Disconnected>();
        }
        finally
        {
            _leavingForSubscription = false;
        }
    }

    /// <summary>
    /// Leaves the quarantine by moving to <see cref="Routing"/>.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    internal async Task LeaveToRouting()
    {
        _leavingToRouting = true;
        try
        {
            await StateMachine.TransitionTo<Routing>();
        }
        finally
        {
            _leavingToRouting = false;
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The permits of an explicit leave end with the state exit. The state machine runs the transitions queued behind
    /// the leave before the leave call returns and reuses this instance if one of them quarantines the observer again,
    /// so a permit that outlived the exit would admit a later queued request and undo that quarantine.
    /// </remarks>
    protected override Task<ObserverState> Leave(ObserverState state)
    {
        _leavingForSubscription = false;
        _leavingToRouting = false;
        return base.Leave(state);
    }
}
