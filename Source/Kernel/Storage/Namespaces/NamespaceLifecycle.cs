// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.Namespaces;

/// <summary>
/// Durable control state stored outside the namespace database. Revisions never reset when a name is reused.
/// </summary>
/// <param name="Namespace">The canonical namespace name.</param>
/// <param name="Incarnation">The physical namespace lifetime.</param>
/// <param name="Created">When this incarnation was reserved.</param>
public record NamespaceLifecycle(EventStoreNamespaceName Namespace, NamespaceIncarnationId Incarnation, DateTimeOffset Created)
{
    /// <summary>The maximum automatic attempts for one removal operation.</summary>
    public const int MaximumAttempts = 5;

    /// <summary>Gets the compare-and-swap revision.</summary>
    public long Revision { get; init; } = 1;

    /// <summary>Gets the highest data generation reserved for this namespace. A new namespace starts at zero.</summary>
    /// <remarks>The development-only kernel reset discards lifecycles and restarts generations.</remarks>
    public long DataGeneration { get; init; }

    /// <summary>
    /// Gets the physical data location, or null to use the namespace name unchanged. A separate location is chosen
    /// only on recreation after removal and is shared with any replacement reserved by aborting a removal.
    /// A scope records its location only when closing, and a scope removed and recreated under the same base
    /// reuses its location. The pre-drop ownership re-check still applies.
    /// </summary>
    public string? StorageName { get; init; }

    /// <summary>Gets the retired marker identity that a prepared replacement may supersede.</summary>
    public NamespaceIncarnationId? PreviousIncarnation { get; init; }

    /// <summary>Gets whether creation notification and listing acknowledgement are still required before opening.</summary>
    public bool NotifyOnOpen { get; init; }

    /// <summary>Gets the lifecycle status.</summary>
    public NamespaceLifecycleStatus Status { get; init; } = NamespaceLifecycleStatus.Preparing;

    /// <summary>Gets the removal operation identity.</summary>
    public Guid OperationId { get; init; }

    /// <summary>Gets the next unacknowledged removal checkpoint.</summary>
    public NamespaceRemovalStage Stage { get; init; }

    /// <summary>Gets the consumed attempt budget for this checkpoint.</summary>
    public int StageAttempts { get; init; }

    /// <summary>Gets the total attempts consumed by this operation.</summary>
    public int TotalAttempts { get; init; }

    /// <summary>Gets the historical attempt count at the start of the latest operator-authorized budget.</summary>
    public int BudgetStartAttempts { get; init; }

    /// <summary>Gets whether an attempt was recorded without an acknowledged completion.</summary>
    public bool AttemptInProgress { get; init; }

    /// <summary>Gets whether a destructive stage has an unknown terminal outcome.</summary>
    public bool DestructiveAttemptOutstanding { get; init; }

    /// <summary>Gets whether any destructive effect, including Forget or observer cleanup, could have been issued.</summary>
    public bool DestructiveActionIssued { get; init; }

    /// <summary>Gets the last attempt time.</summary>
    public DateTimeOffset? LastAttemptAt { get; init; }

    /// <summary>Gets the earliest automatic retry time.</summary>
    public DateTimeOffset? RetryAt { get; init; }

    /// <summary>Gets the current attempt's observation deadline. Expiry never proves its effects stopped.</summary>
    public DateTimeOffset? Deadline { get; init; }

    /// <summary>Gets the last stable diagnostic code, never an exception message.</summary>
    public string LastFailure { get; init; } = string.Empty;

    /// <summary>
    /// Gets the system event sequence's tail when removal began. Reactions to notifications up to it must have run
    /// before the namespace is dropped; null when removal began before this was recorded.
    /// </summary>
    public EventSequenceNumber? ReactionsSettleThrough { get; init; }

    /// <summary>Creates an already initialized lifecycle.</summary>
    /// <param name="name">The canonical name.</param>
    /// <param name="incarnation">The installed marker identity.</param>
    /// <param name="now">The creation time.</param>
    /// <returns>The open lifecycle.</returns>
    public static NamespaceLifecycle Open(EventStoreNamespaceName name, NamespaceIncarnationId incarnation, DateTimeOffset now) =>
        new(name, incarnation, now) { Status = NamespaceLifecycleStatus.Open };

    /// <summary>Closes admission before any removal effect is issued.</summary>
    /// <param name="operationId">The new removal operation.</param>
    /// <param name="now">The operation start time.</param>
    /// <param name="reactionsSettleThrough">The system event sequence's tail, whose reactions must run before the drop.</param>
    /// <returns>The next control state.</returns>
    /// <exception cref="InvalidOperationException">The incarnation is not open or the operation identity is unspecified.</exception>
    public NamespaceLifecycle BeginRemoval(Guid operationId, DateTimeOffset now, EventSequenceNumber? reactionsSettleThrough = null)
    {
        if (Status != NamespaceLifecycleStatus.Open || operationId == Guid.Empty)
        {
            throw new InvalidOperationException("Only an open incarnation may begin a new removal operation.");
        }
        return this with
        {
            Revision = Revision + 1,
            Status = NamespaceLifecycleStatus.Closing,
            OperationId = operationId,
            Stage = NamespaceRemovalStage.CloseMarker,
            RetryAt = now,
            ReactionsSettleThrough = reactionsSettleThrough
        };
    }

    /// <summary>Consumes an attempt before issuing its effect.</summary>
    /// <param name="now">The attempt time.</param>
    /// <returns>The state which must be acknowledged by compare-and-swap before issuing the effect.</returns>
    /// <exception cref="InvalidOperationException">The operation is not closing or already has an outstanding attempt.</exception>
    public NamespaceLifecycle BeginAttempt(DateTimeOffset now)
    {
        if (Status != NamespaceLifecycleStatus.Closing || AttemptInProgress)
        {
            throw new InvalidOperationException("An attempt requires an idle closing operation.");
        }
        if (TotalAttempts - BudgetStartAttempts >= MaximumAttempts)
        {
            return RequireRecovery("NamespaceRemovalBudgetExhausted");
        }
        return this with
        {
            Revision = Revision + 1,
            StageAttempts = StageAttempts + 1,
            TotalAttempts = TotalAttempts + 1,
            LastAttemptAt = now,
            Deadline = now.AddSeconds(30),
            RetryAt = null,
            AttemptInProgress = true,
            DestructiveActionIssued = DestructiveActionIssued || NamespaceRemovalStages.IsDestructive(Stage),
            DestructiveAttemptOutstanding = NamespaceRemovalStages.IsDestructive(Stage)
        };
    }

    /// <summary>Records the next stage's intent before its effect is issued within the current attempt.</summary>
    /// <returns>The state which must be acknowledged before issuing the stage.</returns>
    /// <exception cref="InvalidOperationException">There is no active attempt or an effect is already outstanding.</exception>
    public NamespaceLifecycle IssueStage()
    {
        if (!AttemptInProgress || DestructiveAttemptOutstanding)
        {
            throw new InvalidOperationException("A stage requires an active attempt without an outstanding destructive effect.");
        }
        return this with
        {
            Revision = Revision + 1,
            DestructiveActionIssued = DestructiveActionIssued || NamespaceRemovalStages.IsDestructive(Stage),
            DestructiveAttemptOutstanding = NamespaceRemovalStages.IsDestructive(Stage)
        };
    }

    /// <summary>Records an acknowledged checkpoint completion.</summary>
    /// <param name="now">The completion time.</param>
    /// <returns>The next checkpoint, or the final tombstone.</returns>
    /// <exception cref="InvalidOperationException">The operation has no outstanding closing attempt.</exception>
    public NamespaceLifecycle CompleteStage(DateTimeOffset now)
    {
        if (Status != NamespaceLifecycleStatus.Closing || !AttemptInProgress)
        {
            throw new InvalidOperationException("Only an outstanding attempt may complete.");
        }
        var next = NamespaceRemovalStages.Next(Stage);
        return this with
        {
            Revision = Revision + 1,
            Stage = next,
            Status = next == NamespaceRemovalStage.Complete ? NamespaceLifecycleStatus.Removed : Status,
            StageAttempts = 0,
            AttemptInProgress = next != NamespaceRemovalStage.Complete,
            DestructiveAttemptOutstanding = false,
            RetryAt = now,
            LastFailure = string.Empty
        };
    }

    /// <summary>Checks whether recovery is waiting for evidence of a Cleanup, Drop or DeleteListing outcome.</summary>
    /// <returns>Whether this checkpoint can be reconciled.</returns>
    public bool CanReconcile() => Status == NamespaceLifecycleStatus.RecoveryRequired &&
        HasOutstandingDestructiveAttempt() && NamespaceRemovalStages.IsReconcilable(Stage);

    /// <summary>Records a storage-verified Cleanup, Drop or DeleteListing outcome without reissuing the checkpoint.</summary>
    /// <param name="now">The reconciliation time.</param>
    /// <returns>The next recovery checkpoint, or the final tombstone.</returns>
    /// <exception cref="InvalidOperationException">The operation has no outstanding attempt that can be reconciled.</exception>
    public NamespaceLifecycle ReconcileStage(DateTimeOffset now)
    {
        if (!CanReconcile())
        {
            throw new InvalidOperationException("Only an outstanding Cleanup, Drop or DeleteListing attempt in recovery may be reconciled.");
        }
        var next = NamespaceRemovalStages.Next(Stage);
        return this with
        {
            Revision = Revision + 1,
            Stage = next,
            Status = next == NamespaceRemovalStage.Complete ? NamespaceLifecycleStatus.Removed : Status,
            StageAttempts = 0,
            AttemptInProgress = false,
            DestructiveAttemptOutstanding = false,
            RetryAt = now,
            Deadline = null,
            LastFailure = string.Empty
        };
    }

    /// <summary>Extends the observation window of an active closing attempt without consuming another attempt.</summary>
    /// <param name="deadline">The new deadline, later than the current deadline.</param>
    /// <returns>The control state with the extended deadline.</returns>
    /// <exception cref="InvalidOperationException">There is no active closing attempt, or its deadline is not extended.</exception>
    public NamespaceLifecycle ExtendAttempt(DateTimeOffset deadline)
    {
        if (this is not { Status: NamespaceLifecycleStatus.Closing, AttemptInProgress: true, Deadline: { } currentDeadline } || deadline <= currentDeadline)
        {
            throw new InvalidOperationException("Only an outstanding closing attempt may be extended to a later deadline.");
        }
        return this with { Revision = Revision + 1, Deadline = deadline };
    }

    /// <summary>Releases an unfinished checkpoint after reconciliation so an operator can resume it.</summary>
    /// <param name="code">The stable diagnostic code saying why the checkpoint did not advance.</param>
    /// <returns>The recovery state at the same checkpoint, without an outstanding attempt.</returns>
    /// <exception cref="InvalidOperationException">The checkpoint may not be repeated after reconciliation.</exception>
    public NamespaceLifecycle ReleaseUnfinishedStage(string code)
    {
        if (!CanReconcile() || !NamespaceRemovalStages.IsRepeatableAfterReconciliation(Stage))
        {
            throw new InvalidOperationException("Only an outstanding Cleanup attempt in recovery may be released.");
        }
        return this with
        {
            Revision = Revision + 1,
            StageAttempts = 0,
            AttemptInProgress = false,
            DestructiveAttemptOutstanding = false,
            Deadline = null,
            LastFailure = code
        };
    }

    /// <summary>
    /// Records that the current checkpoint's effect is still waiting for something outside the owner's turn, such as
    /// grains to deactivate. The attempt stays open until its deadline; a later wake reissues the checkpoint.
    /// </summary>
    /// <param name="code">The stable diagnostic code saying what is awaited.</param>
    /// <returns>The control state with nothing outstanding.</returns>
    /// <exception cref="InvalidOperationException">The checkpoint may not be reissued, or there is no open attempt.</exception>
    public NamespaceLifecycle DeferStage(string code)
    {
        if (!IsOpenAttemptAt(Stage))
        {
            throw new InvalidOperationException("Only an open attempt at a reissuable checkpoint may wait.");
        }
        return this with { Revision = Revision + 1, DestructiveAttemptOutstanding = false, LastFailure = code };
    }

    /// <summary>Issues the current checkpoint again within its open attempt, after an unknown or deferred outcome.</summary>
    /// <returns>The state which must be acknowledged by compare-and-swap before issuing the effect again.</returns>
    /// <exception cref="InvalidOperationException">The checkpoint may not be reissued, or there is no open attempt.</exception>
    public NamespaceLifecycle ReissueStage()
    {
        if (!IsOpenAttemptAt(Stage))
        {
            throw new InvalidOperationException("Only an open attempt at a reissuable checkpoint may be reissued.");
        }
        return this with { Revision = Revision + 1, DestructiveActionIssued = true, DestructiveAttemptOutstanding = true };
    }

    /// <summary>Returns to an earlier checkpoint within the current attempt, keeping the consumed budget.</summary>
    /// <param name="stage">The checkpoint to run again.</param>
    /// <param name="code">The stable diagnostic code saying why.</param>
    /// <returns>The control state at the earlier checkpoint.</returns>
    /// <exception cref="InvalidOperationException">There is no open attempt, or the checkpoint may not be reissued.</exception>
    public NamespaceLifecycle ReturnToStage(NamespaceRemovalStage stage, string code)
    {
        if (!IsOpenAttemptAt(stage))
        {
            throw new InvalidOperationException("Only an open attempt may return to a reissuable checkpoint.");
        }
        return this with
        {
            Revision = Revision + 1,
            Stage = stage,
            StageAttempts = 0,
            DestructiveAttemptOutstanding = false,
            LastFailure = code
        };
    }

    /// <summary>Records a terminal failed attempt without refunding its budget.</summary>
    /// <param name="code">The stable diagnostic code.</param>
    /// <param name="now">The terminal failure time.</param>
    /// <returns>The retryable or recovery-required control state.</returns>
    public NamespaceLifecycle FailAttempt(string code, DateTimeOffset now)
    {
        var failed = this with
        {
            Revision = Revision + 1,
            AttemptInProgress = false,
            DestructiveAttemptOutstanding = false,
            RetryAt = now.AddMinutes(1),
            LastFailure = code
        };
        return TotalAttempts - BudgetStartAttempts >= MaximumAttempts
            ? failed with { Status = NamespaceLifecycleStatus.RecoveryRequired }
            : failed;
    }

    /// <summary>
    /// Recovers activation. An unknown outcome is reissued by the next attempt only for a reissuable checkpoint; any
    /// other unknown destructive outcome requires an operator.
    /// </summary>
    /// <param name="now">The recovery time.</param>
    /// <returns>The recovered control state with consumed budgets preserved.</returns>
    public NamespaceLifecycle RecoverOutstandingAttempt(DateTimeOffset now)
    {
        if (!AttemptInProgress) return this;
        if (DestructiveAttemptOutstanding && !NamespaceRemovalStages.IsReissuable(Stage)) return RequireRecovery("NamespaceRemovalOutcomeUnknown");
        return this with { Revision = Revision + 1, AttemptInProgress = false, RetryAt = now };
    }

    /// <summary>Stops automatic recovery while preserving all operation identity and attempt metadata.</summary>
    /// <param name="code">The stable diagnostic code.</param>
    /// <returns>The recovery-required control state.</returns>
    public NamespaceLifecycle RequireRecovery(string code) => this with
    {
        Revision = Revision + 1,
        Status = NamespaceLifecycleStatus.RecoveryRequired,
        LastFailure = code
    };

    bool HasOutstandingDestructiveAttempt() => AttemptInProgress && DestructiveAttemptOutstanding;

    bool IsOpenAttemptAt(NamespaceRemovalStage stage) =>
        Status == NamespaceLifecycleStatus.Closing && AttemptInProgress && NamespaceRemovalStages.IsReissuable(stage);
}
