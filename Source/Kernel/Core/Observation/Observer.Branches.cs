// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.EventSequences.Branches;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    async Task<IAsyncDisposable?> AdmitRehearsalObserverStart()
    {
        if (!BranchScope.TryParse(_observerKey.Namespace, out var scope) || !scope.IsRehearsal)
        {
            return null;
        }

        return await TryAdmitObserverStart(scope) ?? throw new RehearsalInUse(scope.Rehearsal!, "it is not registered or is reserved for discard");
    }

    async Task<IAsyncDisposable?> TryAdmitObserverStart(BranchScope scope)
    {
        var catalog = GrainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(_observerKey.EventStore, scope.Namespace));
        var admission = Guid.NewGuid();
        return await catalog.TryAdmitRehearsalObserver(scope.Rehearsal!, admission)
            ? new RehearsalObserverAdmission(catalog, admission)
            : null;
    }

    /// <summary>
    /// Position an observer of the event log of a rehearsal or branch after what it reads of its origin, when it has nothing to do there.
    /// </summary>
    /// <param name="storageWasReset">Whether the observer has never been persisted.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// <para>
    /// A branch reads its event log as one sequence, the origin up to the fork point and then its own events, and its
    /// read models start from the origin's as they were at the fork point. An observer that started from the first event
    /// would apply the origin's events a second time, so a new one starts with the branch's own events.
    /// </para>
    /// <para>
    /// A rehearsal reads production's event log up to its first own event, marked as copies. A copy only changes an
    /// instance the rehearsal took over after it, and nothing of the rehearsal comes before its first own event, so those
    /// events never change anything live: an observer that is not replaying starts after them.
    /// </para>
    /// <para>
    /// A replay still starts from the first event, and rebuilds the read models from the whole sequence.
    /// </para>
    /// </remarks>
    async Task PositionAtForkPointWhenNew(bool storageWasReset)
    {
        if (!_observerKey.EventSequenceId.IsEventLog || !BranchScope.TryParse(_observerKey.Namespace, out var scope))
        {
            return;
        }

        if (scope.IsRehearsal)
        {
            await PositionAfterProductionHistory();
            return;
        }

        if (!storageWasReset)
        {
            return;
        }

        var branch = await GrainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(_observerKey.EventStore, scope.Namespace)).Find(scope);
        if (branch?.ForkPoint.IsActualValue != true)
        {
            return;
        }

        PositionAtOrAfter(branch.ForkPoint.Next());
    }

    /// <summary>
    /// Replay the same projection or reducer in every open rehearsal and branch of the namespace, after it was replayed in production.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Definitions are shared by production and every rehearsal and branch of it, so a replay after a definition changed
    /// rebuilds production's read model with the new definition while the copies a rehearsal or branch holds were built
    /// with the old one. Each of them rebuilds its own read model from its whole event log, which holds everything it
    /// sees of its origin, so the order they replay in does not matter.
    /// </para>
    /// <para>
    /// The replays are only asked for: this observer does not wait for another observer while it completes its own replay.
    /// Reactors are never replayed this way, since replaying them repeats their side effects.
    /// </para>
    /// </remarks>
    /// <returns>Awaitable task.</returns>
    async Task ReplayInRehearsalsAndBranches()
    {
        if (!_observerKey.EventSequenceId.IsEventLog ||
            BranchScope.IsScoped(_observerKey.Namespace) ||
            Definition.Type is not (ObserverType.Projection or ObserverType.Reducer))
        {
            return;
        }

        IEnumerable<BranchDescriptor> open;
        try
        {
            open = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Branches.GetOpen() ?? [];
        }
        catch (Exception exception)
        {
            logger.FailedFindingRehearsalsAndBranchesToReplay(exception);
            return;
        }

        foreach (var branch in open)
        {
            _ = AskForReplay(branch);
        }
    }

    async Task AskForReplay(BranchDescriptor branch)
    {
        try
        {
            // Keep scope resolution inside the try so one unaddressable entry cannot stop the others.
            var scoped = BranchScope.For(_observerKey.Namespace, branch).ScopedNamespace;
            var observer = GrainFactory.GetGrain<IObserver>(_observerKey with { Namespace = scoped });
            if (await observer.RequestReplay() == ReplayRequestOutcome.Refused)
            {
                logger.ReplayRefusedInRehearsalOrBranch(scoped);
            }
        }
        catch (Exception exception)
        {
            logger.FailedReplayingInRehearsalOrBranch(exception, branch.Name);
        }
    }

    /// <summary>
    /// Move an observer of a rehearsal's event log past production's events it reads before its first own event, before
    /// catching up: an observer that subscribed before the rehearsal's first event would otherwise read all of
    /// production's history only to apply none of it.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task SkipProductionHistoryOfRehearsal()
    {
        if (_observerKey.EventSequenceId.IsEventLog &&
            BranchScope.TryParse(_observerKey.Namespace, out var scope) &&
            scope.IsRehearsal)
        {
            await PositionAfterProductionHistory();
        }
    }

    async Task PositionAfterProductionHistory()
    {
        if (State.IsReplaying ||
            State.RunningState == ObserverRunningState.Replaying ||
            !State.NextEventSequenceNumber.IsActualValue ||
            storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).GetEventSequence(_observerKey.EventSequenceId) is not IBranchEventSequenceStorage eventLog ||
            await eventLog.GetForkPoint() is not { IsActualValue: true } productionTail)
        {
            return;
        }

        PositionAtOrAfter(productionTail.Next());
    }

    void PositionAtOrAfter(Concepts.Events.EventSequenceNumber first)
    {
        if (!State.NextEventSequenceNumber.IsActualValue || State.NextEventSequenceNumber.Value < first.Value)
        {
            State = State with { NextEventSequenceNumber = first };
        }
    }

    sealed class RehearsalObserverAdmission(IBranchCatalog catalog, Guid admission) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => new(catalog.ReleaseRehearsalObserver(admission));
    }
}
