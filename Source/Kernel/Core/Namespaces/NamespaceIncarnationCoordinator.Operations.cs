// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces;

public sealed partial class NamespaceIncarnationCoordinator
{
    /// <summary>Authorizes another bounded budget without changing operation or incarnation identity.</summary>
    /// <param name="operation">The observed operation identity.</param>
    /// <param name="revision">The observed revision.</param>
    /// <returns>The acknowledged closing state.</returns>
    /// <exception cref="NamespaceRecoveryRequired">An outstanding effect must first be reconciled to a terminal outcome.</exception>
    public async Task<NamespaceLifecycle> Resume(Guid operation, long revision)
    {
        var current = await RecoveryState(operation, revision);
        if (HasOutstandingAttempt(current)) throw new NamespaceRecoveryRequired(name);
        var next = current with
        {
            Revision = current.Revision + 1,
            Status = NamespaceLifecycleStatus.Closing,
            BudgetStartAttempts = current.TotalAttempts,
            StageAttempts = 0,
            RetryAt = clock.GetUtcNow(),
            Deadline = null
        };
        await effects.EnsureWake(next.Revision);
        return await Save(current, next);
    }

    /// <summary>Records a verified outcome or releases an unfinished Cleanup without issuing the effect again.</summary>
    /// <param name="operation">The observed operation identity.</param>
    /// <param name="revision">The observed revision.</param>
    /// <returns>A checkpoint to resume or the acknowledged removal tombstone.</returns>
    /// <exception cref="NamespaceLifecycleChanged">The observed operation, revision, or incarnation no longer matches.</exception>
    /// <exception cref="NamespaceRemovalNotReconcilable">There is no outstanding recovery attempt at Cleanup, Drop or DeleteListing.</exception>
    /// <exception cref="NamespaceRemovalOutcomeUnverified">The effect is still running on this silo, or storage did not verify the terminal outcome of Drop or DeleteListing.</exception>
    public async Task<NamespaceLifecycle> Reconcile(Guid operation, long revision)
    {
        var current = await ReconciliationState(operation, revision);
        if (eventStore is not null && abandonedEffects?.IsRunning((eventStore, current.Namespace, current.OperationId, current.Stage)) == true)
        {
            throw new NamespaceRemovalOutcomeUnverified();
        }
        var reached = await effects.OutcomeReached(current);
        if (!reached && !NamespaceRemovalStages.IsRepeatableAfterReconciliation(current.Stage)) throw new NamespaceRemovalOutcomeUnverified();

        // Evidence belongs to the lifetime observed before the read. The storage CAS uses the revision, which
        // never resets, even across incarnations, so a change after this check also loses the conditional write.
        var observed = await ReconciliationState(operation, revision);
        if (observed.Incarnation != current.Incarnation) throw new NamespaceLifecycleChanged(name);
        return reached
            ? await SaveReconciledStage(observed)
            : await Save(observed, observed.ReleaseUnfinishedStage("NamespaceObserversRemain"));
    }

    /// <summary>Aborts only pre-destructive removal, replacing the retired lifetime rather than reopening it.</summary>
    /// <param name="operation">The observed operation identity.</param>
    /// <param name="revision">The observed revision.</param>
    /// <returns>The acknowledged replacement, ready for the ordinary initialization protocol.</returns>
    /// <exception cref="NamespaceRemovalCannotBeAborted">An effect is in progress, destructive, or has an unknown outcome.</exception>
    /// <exception cref="NamespaceRecoveryRequired">The retired marker cannot be acknowledged closed.</exception>
    public async Task<NamespaceLifecycle> Abort(Guid operation, long revision)
    {
        var current = await RecoveryState(operation, revision);
        RequireAbortable(current);
        if (!await marker.TryClose(current.Incarnation)) throw new NamespaceRecoveryRequired(name);
        var next = new NamespaceLifecycle(current.Namespace, new NamespaceIncarnationId(Guid.NewGuid()), clock.GetUtcNow())
        {
            Revision = current.Revision + 1,
            PreviousIncarnation = current.Incarnation,
            DataGeneration = current.DataGeneration,
            StorageName = current.StorageName,
            OperationId = current.OperationId,
            TotalAttempts = current.TotalAttempts,
            BudgetStartAttempts = current.TotalAttempts,
            LastAttemptAt = current.LastAttemptAt,
            LastFailure = "NamespaceRemovalAborted"
        };
        await effects.EnsureWake(next.Revision);
        return await Save(current, next);
    }

    static bool HasOutstandingAttempt(NamespaceLifecycle current) => current.AttemptInProgress || current.DestructiveAttemptOutstanding;

    static void RequireAbortable(NamespaceLifecycle current)
    {
        if (HasOutstandingAttempt(current) || current.DestructiveActionIssued) throw new NamespaceRemovalCannotBeAborted();
    }

    async Task<NamespaceLifecycle> SaveReconciledStage(NamespaceLifecycle current)
    {
        var reconciled = await Save(current, current.ReconcileStage(clock.GetUtcNow()));
        if (current.Stage == NamespaceRemovalStage.Drop) await effects.ReleaseReconciledDrop(reconciled);
        if (reconciled.Status == NamespaceLifecycleStatus.Removed) await effects.ReleaseReconciledListing(reconciled);
        return reconciled;
    }

    async Task<NamespaceLifecycle> ReconciliationState(Guid operation, long revision)
    {
        var current = await lifecycle.Get(name) ?? throw new NamespaceLifecycleChanged(name);
        if (current.Revision != revision || current.OperationId != operation) throw new NamespaceLifecycleChanged(name);
        if (!current.CanReconcile()) throw new NamespaceRemovalNotReconcilable();
        if (operation == Guid.Empty) throw new NamespaceLifecycleChanged(name);
        return current;
    }

    async Task<NamespaceLifecycle> RecoveryState(Guid operation, long revision)
    {
        var current = await lifecycle.Get(name) ?? throw new NamespaceLifecycleChanged(name);
        RequireRecoveryOperation(current, operation, revision);
        return current;
    }

    void RequireRecoveryOperation(NamespaceLifecycle current, Guid operation, long revision)
    {
        if (operation == Guid.Empty) throw new NamespaceLifecycleChanged(name);
        if (current.Status != NamespaceLifecycleStatus.RecoveryRequired) throw new NamespaceLifecycleChanged(name);
        if (current.OperationId != operation) throw new NamespaceLifecycleChanged(name);
        if (current.Revision != revision) throw new NamespaceLifecycleChanged(name);
    }
}
