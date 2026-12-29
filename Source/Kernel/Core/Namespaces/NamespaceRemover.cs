// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reactors.Kernel;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Represents an implementation of <see cref="INamespaceRemover"/>.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for working with grains.</param>
/// <param name="storage">The <see cref="IStorage"/> for the event stores.</param>
/// <param name="reminderTable">The <see cref="IReminderTable"/> holding the persistent reminders of the observers.</param>
/// <param name="logger">The <see cref="ILogger{TCategoryName}"/>.</param>
/// <param name="namespaceCasing">The namespace casing cache.</param>
/// <param name="grainDeactivation">The service for deactivating the namespace's grains across the cluster.</param>
/// <param name="cacheRelease">The service for forgetting the namespace's caches across the cluster.</param>
/// <param name="incarnations">The optional lifecycle routing, used whenever the event store's storage supports it.</param>
/// <param name="clock">The clock for the lifecycle attempt deadline.</param>
public class NamespaceRemover(
    IGrainFactory grainFactory,
    IStorage storage,
    IReminderTable reminderTable,
    ILogger<NamespaceRemover> logger,
    INamespaceCasing namespaceCasing,
    INamespaceGrainDeactivation grainDeactivation,
    INamespaceCacheRelease cacheRelease,
    INamespaceIncarnations? incarnations = null,
    TimeProvider? clock = null) : INamespaceRemover, INamespaceRemovalSteps
{
    const string ObserverGrainType = "observer";
    const int MaxRemovalAttempts = 5;
    static readonly TimeSpan _removalRetryDelay = TimeSpan.FromSeconds(1);
    static readonly TimeSpan _maximumGrainRelease = TimeSpan.FromSeconds(30);
    static readonly TimeSpan _minimumGrainRelease = TimeSpan.FromSeconds(1);

    /// <summary>The most a best-effort release may take once a silo is known not to answer, or for the sweep of a store without namespace lifecycles.</summary>
    static readonly TimeSpan _bestEffortRelease = TimeSpan.FromSeconds(2);

    /// <summary>One attempt's 30-second window, plus the owner's 5-second wake period that ends an expired attempt, with margin.</summary>
    static readonly TimeSpan _lifecycleWaitLimit = TimeSpan.FromSeconds(45);
    static readonly TimeSpan _lifecyclePollInterval = TimeSpan.FromMilliseconds(250);
    static readonly ObserverId[] _namespaceReactors =
    [
        $"$system.{typeof(NamespacesReactor).GetReactorId()}",
        $"$system.{typeof(ReactorsReactor).GetReactorId()}"
    ];

    readonly TimeProvider _clock = clock ?? TimeProvider.System;

    IEventStoreStorage SystemStore => storage.GetEventStore(EventStoreName.System);

    /// <inheritdoc/>
    public async Task RemoveRehearsal(EventStoreName eventStore, BranchScope scope)
    {
        var @namespace = RehearsalDiscardScope.EnsureSuffixed(scope);
        try
        {
            await Remove(eventStore, @namespace);
        }
        catch (NamespaceIncarnationUnavailable error) when (error.IsLifecycleNotFound)
        {
            // Registration can provision a SQL database before the first append lists the namespace.
            if (!await storage.GetEventStore(eventStore).HasOwnNamespaceData(@namespace))
            {
                return;
            }

            var listed = await grainFactory.GetGrain<INamespaces>(eventStore).EnsureCanonical(@namespace);
            if (listed != @namespace)
            {
                throw new RehearsalDiscardTargetCollision(@namespace.Value);
            }

            await Remove(eventStore, @namespace);
        }
    }

    /// <inheritdoc/>
    public async Task Remove(EventStoreName eventStore, EventStoreNamespaceName @namespace, NamespaceIncarnationId? expectedIncarnation = default)
    {
        GuardDefaultNamespace(eventStore, @namespace);
        if (incarnations?.SupportsLifecycle(eventStore) == true)
        {
            await RemoveThroughLifecycle(incarnations, eventStore, @namespace, expectedIncarnation);
            return;
        }

        // Without lifecycles there is no incarnation to compare, so a pinned removal cannot be honored and must not fall back to an unpinned one.
        if (expectedIncarnation is not null) throw new NamespaceIncarnationUnavailable(eventStore);
        logger.RemovingNamespace(eventStore, @namespace);
        await Execute(eventStore, @namespace, NamespaceRemovalStage.Forget);
        await Execute(eventStore, @namespace, NamespaceRemovalStage.Cleanup);

        // Without the incarnation fence nothing refuses a late write, so active grains are flushed and released while
        // their data still exists, and the steps after it keep the order a raced activation needs.
        await grainDeactivation.DeactivateGrainsOf(eventStore, @namespace, waitUntilDeactivated: true);
        var eventStoreStorage = storage.GetEventStore(eventStore);
        await eventStoreStorage.DropNamespace(@namespace);
        await eventStoreStorage.Namespaces.Delete(@namespace);

        // A subscription or append may have ensured the namespace again after the first Forget. Once its record
        // is deleted, clear that registration so a fresh grain can recreate it rather than trusting stale state.
        await grainFactory.GetGrain<INamespaces>(eventStore).Forget(@namespace);
        namespaceCasing.Forget(eventStore, @namespace);

        // Grains activated by calls that raced removal may still hold released storage or stale state.
        // Deactivate them so the next call activates against fresh storage and can create the namespace again.
        await grainDeactivation.DeactivateGrainsOf(eventStore, @namespace, waitUntilDeactivated: false);
        await SweepCaches(eventStore, @namespace, deadline: null, _bestEffortRelease);
        logger.RemovedNamespace(eventStore, @namespace);
    }

    /// <inheritdoc/>
    public Task Execute(EventStoreName eventStore, EventStoreNamespaceName @namespace, NamespaceRemovalStage stage) =>
        Execute(eventStore, @namespace, stage, deadline: null);

    /// <inheritdoc/>
    public Task<NamespaceRemovalStageOutcome> ExecuteForIncarnation(EventStoreName eventStore, NamespaceLifecycle state, Action? progressed = null)
    {
        GuardDefaultNamespace(eventStore, state.Namespace);
        return state.Stage switch
        {
            NamespaceRemovalStage.SettleReactions => SettleReactions(eventStore, state.Namespace, state.ReactionsSettleThrough),
            NamespaceRemovalStage.Deactivate => Deactivate(eventStore, state.Namespace, state.Deadline),
            NamespaceRemovalStage.VerifyDropped => VerifyDropped(eventStore, state),
            NamespaceRemovalStage.Drop => Completed(storage.GetEventStore(eventStore).DropNamespaceForIncarnation(state)),
            NamespaceRemovalStage.DeleteListing => Completed(DeleteListing(eventStore, state.Namespace, state.Deadline, state.LastFailure == NamespaceRemovalRecovery.CachesNotForgottenCode)),
            _ => Completed(Execute(eventStore, state.Namespace, state.Stage, state.Deadline, progressed))
        };
    }

    /// <inheritdoc/>
    public async Task<bool> OutcomeReached(EventStoreName eventStore, NamespaceLifecycle state)
    {
        GuardDefaultNamespace(eventStore, state.Namespace);
        return state.Stage switch
        {
            NamespaceRemovalStage.Cleanup => !await ObserversRemain(eventStore, state.Namespace),
            NamespaceRemovalStage.Drop => !await storage.GetEventStore(eventStore).NamespaceDataRemains(state),
            NamespaceRemovalStage.DeleteListing => !await storage.GetEventStore(eventStore).Namespaces.IsListed(state.Namespace),
            _ => false
        };
    }

    /// <inheritdoc/>
    public Task ReleaseReconciledListing(EventStoreName eventStore, NamespaceLifecycle state) =>
        ReleaseListing(eventStore, state.Namespace, _clock.GetUtcNow() + _maximumGrainRelease + _maximumGrainRelease, _maximumGrainRelease);

    /// <inheritdoc/>
    public async Task<EventSequenceNumber?> GetReactionsSettleThrough()
    {
        // Both reactors consume NamespaceAdded, but neither is required to advance its cursor for unrelated events.
        var tail = await SystemStore.GetNamespace(EventStoreNamespaceName.Default)
            .GetEventSequence(EventSequenceId.System).GetTailSequenceNumber([typeof(NamespaceAdded).GetEventType()]);
        return tail.IsActualValue ? tail : null;
    }

    /// <inheritdoc/>
    public async Task ForgetForIncarnation(EventStoreName eventStore, NamespaceLifecycle state)
    {
        GuardDefaultNamespace(eventStore, state.Namespace);
        if (NamespaceNameRules.ContainsComma(state.Namespace.Value)) await RemoveObservers(eventStore, state.Namespace);
        await grainFactory.GetGrain<INamespaces>(eventStore).ForgetIncarnation(state.Namespace, state.Incarnation, state.OperationId);
    }

    /// <summary>
    /// Try to parse the key of an observer grain.
    /// </summary>
    /// <param name="value">The key to parse.</param>
    /// <param name="key">The parsed <see cref="ObserverKey"/>.</param>
    /// <returns>True if the key was an observer key; otherwise false.</returns>
    internal static bool TryParseKey(string value, out ObserverKey key)
    {
        try
        {
            key = ObserverKey.Parse(value);
            return true;
        }
        catch (Exception)
        {
            key = ObserverKey.NotSet;
            return false;
        }
    }

    static void GuardDefaultNamespace(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        // Storage may match names to an existing database regardless of case, so a case variant of the default
        // namespace stands for it as well.
        if (string.Equals(@namespace.Value, EventStoreNamespaceName.Default.Value, StringComparison.OrdinalIgnoreCase))
        {
            throw new NamespaceCannotBeRemoved(eventStore, @namespace);
        }
    }

    static bool IsFatal(Exception exception) =>
        exception is OutOfMemoryException or InsufficientExecutionStackException or AccessViolationException;

    /// <summary>
    /// Gets whether a lifecycle read still describes the removal first observed: the same operation on the same
    /// incarnation. Only its own Removed outcome counts as completion, never a newer lifecycle for the name.
    /// </summary>
    /// <param name="first">The first lifecycle read, or null before any.</param>
    /// <param name="current">The lifecycle just read.</param>
    /// <returns>Whether it is the same removal.</returns>
    static bool IsSameRemoval(NamespaceLifecycle? first, NamespaceLifecycle? current) =>
        current is not null &&
        (first is null || (current.OperationId == first.OperationId && current.Incarnation == first.Incarnation));

    static async Task<NamespaceRemovalStageOutcome> Completed(Task stage)
    {
        await stage;
        return NamespaceRemovalStageOutcome.Completed;
    }

    async Task RemoveThroughLifecycle(INamespaceIncarnations lifecycle, EventStoreName eventStore, EventStoreNamespaceName @namespace, NamespaceIncarnationId? expectedIncarnation)
    {
        try
        {
            await lifecycle.Remove(eventStore, @namespace, expectedIncarnation);
            return;
        }
        catch (NamespaceClosing)
        {
            // The owner returns while its attempt waits for work outside its turn, such as grains still deactivating,
            // and its timer continues the attempt. Removal still returns once the namespace is removed, so the wait for
            // that attempt happens here, outside the owner's turn, reading the lifecycle it persists.
        }

        var lifecycles = lifecycle.GetStorage(eventStore).NamespaceLifecycles;
        var waitUntil = _clock.GetUtcNow() + _lifecycleWaitLimit;
        NamespaceLifecycle? removing = null;
        while (true)
        {
            var current = await lifecycles.Get(@namespace);
            if (removing is null && current is not null && expectedIncarnation is not null && current.Incarnation != expectedIncarnation)
            {
                throw new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch);
            }
            if (!IsSameRemoval(removing, current)) throw new NamespaceClosing(@namespace);
            removing = current;

            // A failed attempt backs off before the owner starts the next one, so the wait covers that retry and the attempt it starts.
            if (current!.Status == NamespaceLifecycleStatus.Closing && !current.AttemptInProgress && current.RetryAt is { } retryAt)
            {
                var retryWindowEnd = retryAt + _lifecycleWaitLimit;
                if (retryWindowEnd > waitUntil) waitUntil = retryWindowEnd;
            }

            switch (current.Status)
            {
                case NamespaceLifecycleStatus.Removed:
                    return;
                case NamespaceLifecycleStatus.RecoveryRequired:
                    throw new NamespaceRecoveryRequired(current.Namespace);

                // Between attempts (an expired attempt ended, the owner's timer has yet to start the next) the lifecycle
                // is still Closing without an attempt in progress; that gap is waited through, not reported as a failure.
                case NamespaceLifecycleStatus.Closing when _clock.GetUtcNow() < waitUntil:
                    await Task.Delay(_lifecyclePollInterval, _clock);
                    break;
                default:
                    // Pending, given up waiting for, or replaced without completing (an aborted removal reopens the
                    // namespace under a new incarnation): none of these is a removal, so it is not reported as one.
                    throw new NamespaceClosing(current.Namespace);
            }
        }
    }

    Task Execute(EventStoreName eventStore, EventStoreNamespaceName @namespace, NamespaceRemovalStage stage, DateTimeOffset? deadline, Action? progressed = null)
    {
        GuardDefaultNamespace(eventStore, @namespace);
        return stage switch
        {
            NamespaceRemovalStage.Forget => Forget(eventStore, @namespace),
            NamespaceRemovalStage.Cleanup => Cleanup(eventStore, @namespace, progressed),
            NamespaceRemovalStage.Drop => storage.GetEventStore(eventStore).DropNamespace(@namespace),
            NamespaceRemovalStage.DeleteListing => DeleteListing(eventStore, @namespace, deadline),
            _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "The lifecycle owner must handle this checkpoint.")
        };
    }

    async Task Forget(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        // A comma-containing legacy name cannot activate once unlisted, even to remove its observers.
        if (NamespaceNameRules.ContainsComma(@namespace.Value))
        {
            await RemoveObservers(eventStore, @namespace);
        }

        // Ordinary names stop being listed before cleanup, preventing forwarding subscriptions from reappearing.
        await grainFactory.GetGrain<INamespaces>(eventStore).Forget(@namespace);
    }

    async Task Cleanup(EventStoreName eventStore, EventStoreNamespaceName @namespace, Action? progressed)
    {
        // Legacy observers cannot activate now, so remove any remaining reminders directly.
        if (NamespaceNameRules.ContainsComma(@namespace.Value))
        {
            await RemoveRemindersOf(eventStore, @namespace, progressed);
            return;
        }

        // Removing an observer reads and deletes its jobs. A namespace removed soon after its first use may not have had
        // its jobs tables created yet, so prepare them (idempotently, under the cluster migration lock) before cleanup.
        await storage.GetEventStore(eventStore).GetNamespace(@namespace).PrepareJobsStorage();
        await RemoveObservers(eventStore, @namespace, progressed);
    }

    async Task<bool> ObserversRemain(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        // Cleanup removes only the reminders of a legacy name; its observer state rows go when the incarnation is forgotten.
        if (!NamespaceNameRules.ContainsComma(@namespace.Value) &&
            (await storage.GetEventStore(eventStore).GetNamespace(@namespace).Observers.GetAll()).Any())
        {
            return true;
        }
        return (await GetObserverReminders(eventStore, @namespace)).Any();
    }

    async Task<NamespaceRemovalStageOutcome> SettleReactions(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceNumber? settleThrough)
    {
        // The reactors to a namespace notification write into the namespace (seeding) or register its observers.
        // Reacting after the drop would recreate its data, so removal waits until they have passed removal's start.
        if (settleThrough is null) return NamespaceRemovalStageOutcome.Completed;
        var observers = SystemStore.GetNamespace(EventStoreNamespaceName.Default).Observers;
        foreach (var reactor in _namespaceReactors)
        {
            var state = await observers.Get(reactor);
            if (state.NextEventSequenceNumber <= settleThrough.Value)
            {
                // The recorded NamespaceReactionsNotSettled code names the checkpoint; this names the reactor behind it.
                logger.WaitingForNamespaceReactor(eventStore, @namespace, reactor, state.NextEventSequenceNumber, settleThrough.Value);
                return NamespaceRemovalStageOutcome.Waiting;
            }
        }
        return NamespaceRemovalStageOutcome.Completed;
    }

    async Task<NamespaceRemovalStageOutcome> Deactivate(EventStoreName eventStore, EventStoreNamespaceName @namespace, DateTimeOffset? deadline)
    {
        // Deactivate is persisted before this checkpoint runs. Once each silo evicts its cached admission, a miss
        // reads the lifecycle and refuses state access. Only then take the inventory of activations that may remain.
        var budget = GrainReleaseBudget(deadline);
        if (budget < _minimumGrainRelease) return NamespaceRemovalStageOutcome.Waiting;
        if (!await cacheRelease.TryForgetEverywhere(eventStore, @namespace, budget)) return NamespaceRemovalStageOutcome.Waiting;

        // A deactivating grain may still need the lifecycle owner. Request deactivation without waiting in its turn.
        budget = GrainReleaseBudget(deadline);
        return budget >= _minimumGrainRelease && await grainDeactivation.TryDrain(eventStore, @namespace, budget)
            ? NamespaceRemovalStageOutcome.Completed
            : NamespaceRemovalStageOutcome.Waiting;
    }

    async Task<NamespaceRemovalStageOutcome> VerifyDropped(EventStoreName eventStore, NamespaceLifecycle state)
    {
        // A grain activated by a call that raced removal, or a late flush, may have recreated the namespace's data.
        // Either sends removal back to deactivating the namespace's grains and dropping it again.
        var @namespace = state.Namespace;
        var budget = GrainReleaseBudget(state.Deadline);
        if (budget < _minimumGrainRelease)
        {
            // Too little time for another inventory is not evidence that grains returned after the previous drain.
            return state.LastFailure == NamespaceRemovalRecovery.CachesNotForgottenCode && !await DataRemains(eventStore, state)
                ? NamespaceRemovalStageOutcome.Waiting
                : NamespaceRemovalStageOutcome.RequiresDeactivation;
        }

        // The inventory comes before the data check. A grain that activated, flushed and deactivated between the two
        // would otherwise leave data behind that neither sees. Only a write made after the data check, by a grain that
        // activated after the inventory, still escapes this stage.
        if (!await grainDeactivation.TryDrain(eventStore, @namespace, budget)) return NamespaceRemovalStageOutcome.RequiresDeactivation;
        if (await DataRemains(eventStore, state)) return NamespaceRemovalStageOutcome.RequiresDeactivation;

        budget = GrainReleaseBudget(state.Deadline);
        return budget >= _minimumGrainRelease && await cacheRelease.TryForgetEverywhere(eventStore, @namespace, budget)
            ? NamespaceRemovalStageOutcome.Completed
            : NamespaceRemovalStageOutcome.Waiting;
    }

    Task<bool> DataRemains(EventStoreName eventStore, NamespaceLifecycle state) =>
        storage.GetEventStore(eventStore).NamespaceDataRemains(state);

    async Task DeleteListing(EventStoreName eventStore, EventStoreNamespaceName @namespace, DateTimeOffset? deadline, bool cacheReleaseTimedOut = false)
    {
        if (cacheReleaseTimedOut) logger.NamespaceCacheReleaseDeadline(eventStore, @namespace);
        await storage.GetEventStore(eventStore).Namespaces.Delete(@namespace);

        // After the bypass, the 30-second deadline, 5-second wake period and two releases of at most 2 seconds each
        // put completion at about 39 seconds plus storage time from the attempt's start, within the caller's 45-second wait.
        await ReleaseListing(eventStore, @namespace, deadline, cacheReleaseTimedOut ? _bestEffortRelease : _maximumGrainRelease);
    }

    async Task ReleaseListing(EventStoreName eventStore, EventStoreNamespaceName @namespace, DateTimeOffset? deadline, TimeSpan maximum)
    {
        namespaceCasing.Forget(eventStore, @namespace);

        // Grains activated by calls that raced removal may still hold released storage or stale state.
        await ReleaseGrains(eventStore, @namespace, deadline, maximum);
        await SweepCaches(eventStore, @namespace, deadline, maximum);
    }

    async Task SweepCaches(EventStoreName eventStore, EventStoreNamespaceName @namespace, DateTimeOffset? deadline, TimeSpan maximum)
    {
        var budget = GrainReleaseBudget(deadline, maximum);
        if (budget >= _minimumGrainRelease) await cacheRelease.TryForgetEverywhere(eventStore, @namespace, budget);
    }

    async Task ReleaseGrains(EventStoreName eventStore, EventStoreNamespaceName @namespace, DateTimeOffset? deadline, TimeSpan maximum)
    {
        // The inventory is taken and the requests are sent before the stage completes, so the sweep cannot select a grain
        // of a namespace recreated after removal. Only the acknowledgements are left to complete on their own.
        // Releasing grains is best effort: the closed marker already refuses their fenced writes, so an inventory that fails
        // or times out (for instance an unreachable silo) is logged and must not fail the destructive stage.
        // The sweep only spends up to half of the attempt time left, keeping the rest for the storage work and later stages.
        var budget = GrainReleaseBudget(deadline, maximum);
        if (budget < _minimumGrainRelease)
        {
            logger.SkippingGrainRelease(eventStore, @namespace);
            return;
        }

        Task acknowledgements;
        try
        {
            acknowledgements = await grainDeactivation.RequestDeactivationOf(eventStore, @namespace, budget);
        }
        catch (Exception exception) when (exception is not OperationCanceledException && !IsFatal(exception))
        {
            // Cancellation from the caller and fatal errors propagate; only a failed or timed out inventory is tolerated.
            logger.ReleasingGrainsFailed(eventStore, @namespace, exception);
            return;
        }

        _ = acknowledgements.ContinueWith(
            task => logger.ReleasingGrainsFailed(eventStore, @namespace, task.Exception!),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Current);
    }

    TimeSpan GrainReleaseBudget(DateTimeOffset? deadline) => GrainReleaseBudget(deadline, _maximumGrainRelease);

    TimeSpan GrainReleaseBudget(DateTimeOffset? deadline, TimeSpan maximum)
    {
        if (deadline is null) return maximum;
        var half = (deadline.Value - _clock.GetUtcNow()) / 2;
        return half < maximum ? half : maximum;
    }

    async Task RemoveObservers(EventStoreName eventStore, EventStoreNamespaceName @namespace, Action? progressed = null)
    {
        var eventStoreStorage = storage.GetEventStore(eventStore);
        var namespaceStorage = eventStoreStorage.GetNamespace(@namespace);

        // Every observer of the namespace is unsubscribed and removed. Removing an observer is what also removes its
        // reminders - left behind, they wake the observer at the next start and bring the namespace back.
        var definitions = (await eventStoreStorage.Observers.GetAll()).ToDictionary(_ => _.Identifier, _ => _.EventSequenceId);
        var fallbackSequences = (await namespaceStorage.GetEventSequences()).ToArray();
        foreach (var state in await namespaceStorage.Observers.GetAll())
        {
            if (definitions.TryGetValue(state.Identifier, out var sequence))
            {
                await UnsubscribeAndRemove(new ObserverKey(state.Identifier, eventStore, @namespace, sequence));
                progressed?.Invoke();
                continue;
            }

            foreach (var eventSequenceId in fallbackSequences)
            {
                await RemoveObserverWithoutDefinition(new ObserverKey(state.Identifier, eventStore, @namespace, eventSequenceId), progressed);
            }
        }

        // Observers that never saved any state - the forwarding observers between event stores and the kernel's own
        // pattern observers - are not found above, but they hold reminders all the same. Find them by their reminders.
        foreach (var (observerKey, _) in await GetObserverReminders(eventStore, @namespace))
        {
            await UnsubscribeAndRemove(observerKey);
            progressed?.Invoke();
        }
    }

    async Task RemoveObserverWithoutDefinition(ObserverKey key, Action? progressed)
    {
        try
        {
            await UnsubscribeAndRemove(key, probingAddress: true);
            progressed?.Invoke();
        }
        catch (ObserverKeyDoesNotMatchDefinition)
        {
            logger.SkippingMismatchingObserverAddress(key);
        }
    }

    async Task UnsubscribeAndRemove(ObserverKey key, bool probingAddress = false)
    {
        var observer = grainFactory.GetGrain<IObserver>(key);
        var step = nameof(IObserver.Unsubscribe);
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                step = nameof(IObserver.Unsubscribe);
                await observer.Unsubscribe();
                step = nameof(IObserver.Remove);
                try
                {
                    await observer.Remove();
                    return;
                }
                catch (ObserverRemovalNotAllowed) when (attempt < MaxRemovalAttempts)
                {
                    // Subscribed again by a subscription that was already on its way; unsubscribe once more.
                    await Task.Delay(_removalRetryDelay, TimeProvider.System);
                }
            }
        }
        catch (Exception error) when (!IsFatal(error) && !(probingAddress && error is ObserverKeyDoesNotMatchDefinition))
        {
            ReportObserverRemovalFailure(key, step, error);
            throw;
        }
    }

    void ReportObserverRemovalFailure(ObserverKey key, string step, Exception error)
    {
        try
        {
            var exceptionType = error.GetType();
            logger.ObserverRemovalFailed(key, step, exceptionType.FullName ?? exceptionType.Name);
        }
        catch (Exception logFailure) when (!IsFatal(logFailure))
        {
            // Do not let a failing logger replace the removal failure.
        }
    }

    async Task RemoveRemindersOf(EventStoreName eventStore, EventStoreNamespaceName @namespace, Action? progressed)
    {
        foreach (var (_, reminder) in await GetObserverReminders(eventStore, @namespace))
        {
            await reminderTable.RemoveRow(reminder.GrainId, reminder.ReminderName, reminder.ETag ?? string.Empty);
            progressed?.Invoke();
        }
    }

    async Task<IEnumerable<(ObserverKey Key, ReminderEntry Reminder)>> GetObserverReminders(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        // The table is read in two ranges because the first does not include a reminder hashed to zero.
        var rows = (await reminderTable.ReadRows(0, uint.MaxValue)).Reminders
            .Concat((await reminderTable.ReadRows(uint.MaxValue, 0)).Reminders);

        var reminders = new List<(ObserverKey Key, ReminderEntry Reminder)>();
        var keys = new HashSet<ObserverKey>();
        foreach (var row in rows)
        {
            if (row.GrainId.Type.ToString() != ObserverGrainType) continue;
            if (!TryParseKey(row.GrainId.Key.ToString(), out var key)) continue;
            if (key.EventStore == eventStore && key.Namespace == @namespace && keys.Add(key)) reminders.Add((key, row));
        }

        return reminders;
    }
}
