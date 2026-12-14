// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Drives persisted removal checkpoints without reissuing destructive work whose outcome is unknown.
/// The owner must install its durable wake before persisting Closing and call this driver on activation and wake.
/// </summary>
/// <param name="storage">The lifecycle storage outside the namespace database.</param>
/// <param name="execute">The effect for one checkpoint; completion must acknowledge the underlying operation, not just its dispatch.</param>
/// <param name="clock">The clock used for the persisted, whole-attempt deadline.</param>
/// <param name="inFlight">Where the owner holds a checkpoint it left running between turns; without it every checkpoint is awaited in the turn.</param>
/// <param name="eventStore">The event store for tracking abandoned effects on this silo.</param>
/// <param name="abandonedEffects">The silo's tracker for unfinished non-reissuable effects.</param>
/// <param name="logger">The logger for the failure behind a failed or unknown-outcome checkpoint, when the owner has one.</param>
/// <remarks>
/// A deadline bounds observation, not the underlying operation. For a checkpoint that is not reissuable, a timeout or
/// destructive failure preserves the outstanding intent and stops automatic recovery: neither a late reply nor reactivation
/// is permission to retry, and an operator must reconcile the provider's outcome first. A reissuable checkpoint is idempotent
/// and acts only on the incarnation recorded with the operation, so a failure or unknown outcome fails the attempt and the
/// checkpoint is issued again within the attempt budget. Every issue is preceded by a compare-and-swap on the lifecycle,
/// so an issue never acts on a record that has since changed. This driver does not authorize resume or abort.
/// </remarks>
public sealed class NamespaceRemovalRecovery(
    INamespaceLifecycleStorage storage,
    Func<NamespaceLifecycle, Task<NamespaceRemovalStageOutcome>> execute,
    TimeProvider clock,
    NamespaceRemovalInFlight? inFlight = null,
    EventStoreName? eventStore = null,
    NamespaceRemovalAbandonedEffects? abandonedEffects = null,
    ILogger? logger = null)
{
    /// <summary>The reason recorded when one or more active silos have not acknowledged cache release.</summary>
    internal const string CachesNotForgottenCode = "NamespaceCachesNotForgotten";

    static readonly TimeSpan _listingBudgetAfterCacheWait = TimeSpan.FromSeconds(30);

    /// <summary>Allows time for an observer's unsubscribe and removal, including retries and the Orleans response timeout.</summary>
    static readonly TimeSpan _cleanupStallWindow = TimeSpan.FromSeconds(60);

    bool _running;

    /// <summary>Attempts bounded progress, preserving consumed budgets across activations.</summary>
    /// <param name="name">The canonical namespace name.</param>
    /// <returns>The latest persisted lifecycle state, if initialized.</returns>
    public async Task<NamespaceLifecycle?> Tick(EventStoreNamespaceName name)
    {
        if (_running) return await storage.Get(name);
        _running = true;
        try
        {
            var current = await storage.Get(name);
            if (current?.Status != NamespaceLifecycleStatus.Closing) return current;
            if (await TryConcludeHeld(current) || await TryContinueWaitingAttempt(current)) return await storage.Get(name);
            current = await RecoverInterruptedAttempt(current);
            if (current is null) return await storage.Get(name);
            if (current.Status != NamespaceLifecycleStatus.Closing || current.RetryAt > clock.GetUtcNow()) return current;
            await BeginAttempt(current);
            return await storage.Get(name);
        }
        finally
        {
            _running = false;
        }
    }

    /// <summary>
    /// Gets whether a checkpoint's effect calls the namespace's grains, which may themselves be waiting for the owner.
    /// Cleanup unsubscribes the namespace's observers, and an observer may be waiting to have the namespace admitted.
    /// </summary>
    /// <param name="stage">The checkpoint.</param>
    /// <returns>Whether its effect must not hold the owner's turn.</returns>
    static bool CallsNamespaceGrains(NamespaceRemovalStage stage) => stage == NamespaceRemovalStage.Cleanup;

    static bool IsWaiting(NamespaceLifecycle current) =>
        current.AttemptInProgress && !current.DestructiveAttemptOutstanding && NamespaceRemovalStages.IsReissuable(current.Stage);

    static string WaitingCode(NamespaceRemovalStage stage) => stage switch
    {
        NamespaceRemovalStage.SettleReactions => "NamespaceReactionsNotSettled",
        NamespaceRemovalStage.VerifyDropped => CachesNotForgottenCode,
        _ => "NamespaceGrainsStillActive"
    };

    bool ShouldEndTurn(NamespaceLifecycle current, Task effect) =>
        inFlight is not null && CallsNamespaceGrains(current.Stage) && !effect.IsCompleted;

    async Task BeginAttempt(NamespaceLifecycle current)
    {
        var begun = await Write(current, current.BeginAttempt(clock.GetUtcNow()));
        if (begun?.Status == NamespaceLifecycleStatus.Closing) await RunAttempt(begun);
    }

    async Task<bool> TryConcludeHeld(NamespaceLifecycle current)
    {
        if (inFlight is null || !inFlight.TryGet(current, out var held)) return false;
        await ConcludeHeld(current, held);
        return true;
    }

    async Task<bool> TryContinueWaitingAttempt(NamespaceLifecycle current)
    {
        if (!IsWaiting(current)) return false;
        await ContinueWaitingAttempt(current);
        return true;
    }

    async Task ContinueWaitingAttempt(NamespaceLifecycle current)
    {
        // A checkpoint that waited for work outside the owner's turn is issued again within its attempt, until the
        // attempt's deadline. The reissue is a compare-and-swap, binding it to this exact operation and incarnation.
        if (current.Deadline is null || current.Deadline <= clock.GetUtcNow())
        {
            await ConcludeExpiredWait(current);
            return;
        }
        var reissued = await Write(current, current.ReissueStage());
        if (reissued is not null) await RunAttempt(reissued);
    }

    async Task ConcludeExpiredWait(NamespaceLifecycle current)
    {
        var now = clock.GetUtcNow();
        if (current.Stage == NamespaceRemovalStage.VerifyDropped && current.LastFailure == CachesNotForgottenCode)
        {
            // The drop and drain were verified before deferring. Only cache acknowledgements may be bypassed.
            // Give DeleteListing its own bounded window, without reissuing Drop or consuming another attempt.
            var listing = await Write(current, current.CompleteStage(now) with
            {
                Deadline = now + _listingBudgetAfterCacheWait,
                LastFailure = CachesNotForgottenCode
            });
            if (listing is not null) await RunAttempt(listing);
            return;
        }

        var code = current.LastFailure.Length > 0 ? current.LastFailure : "NamespaceRemovalDeadlineExceeded";
        await Write(current, current.FailAttempt(code, now));
    }

    async Task<NamespaceLifecycle?> RecoverInterruptedAttempt(NamespaceLifecycle current) => current.AttemptInProgress
        ? await Write(current, current.RecoverOutstandingAttempt(clock.GetUtcNow()))
        : current;

    async Task RunAttempt(NamespaceLifecycle current)
    {
        while (current.Status == NamespaceLifecycleStatus.Closing)
        {
            var issued = await PrepareStage(current);
            if (issued is null) return;
            current = issued;
            var outcome = await ExecuteStage(current);
            if (outcome is null) return;
            var completed = await Write(current, AfterStage(current, outcome.Value));
            if (completed is null || outcome == NamespaceRemovalStageOutcome.Waiting) return;
            current = completed;
        }
    }

    async Task ConcludeHeld(NamespaceLifecycle current, Task<(NamespaceRemovalStageOutcome Outcome, Exception? Error)> held)
    {
        // The checkpoint was issued once and is still the persisted one; its effect is concluded, never issued again.
        if (!held.IsCompleted)
        {
            await CheckHeldDeadline(current, held);
            return;
        }
        inFlight!.Release();
        var outcome = await Conclude(current, await held);
        if (outcome is null) return;
        var completed = await Write(current, AfterStage(current, outcome.Value));
        if (completed is not null && outcome != NamespaceRemovalStageOutcome.Waiting) await RunAttempt(completed);
    }

    async Task CheckHeldDeadline(NamespaceLifecycle current, Task held)
    {
        var now = clock.GetUtcNow();
        if (current.Deadline > now) return;

        if (current.Deadline is not null && inFlight!.ProgressedSinceLastCheck())
        {
            var deadline = now + _cleanupStallWindow;
            var renewed = await Write(current, current.ExtendAttempt(deadline));
            if (renewed is not null)
            {
                inFlight.Rebind(renewed);
                logger?.NamespaceRemovalCleanupExtended(renewed.Namespace, renewed.OperationId, deadline);
            }
            return;
        }

        if (eventStore is { } store)
        {
            abandonedEffects?.Track((store, current.Namespace, current.OperationId, current.Stage), held);
        }
        inFlight!.Release();
        await Write(current, Unfinished(current, "NamespaceRemovalOutcomeUnknown"));
    }

    NamespaceLifecycle AfterStage(NamespaceLifecycle current, NamespaceRemovalStageOutcome outcome) => outcome switch
    {
        NamespaceRemovalStageOutcome.Waiting => current.DeferStage(WaitingCode(current.Stage)),
        NamespaceRemovalStageOutcome.RequiresDeactivation => current.ReturnToStage(NamespaceRemovalStage.Deactivate, "NamespaceDataRemainsAfterDrop"),
        _ when current.Stage == NamespaceRemovalStage.DeleteListing && current.LastFailure == CachesNotForgottenCode =>
            current.CompleteStage(clock.GetUtcNow()) with { LastFailure = CachesNotForgottenCode },
        _ => current.CompleteStage(clock.GetUtcNow())
    };

    async Task<NamespaceLifecycle?> PrepareStage(NamespaceLifecycle current)
    {
        if (current.Deadline is null || current.Deadline <= clock.GetUtcNow())
        {
            await Write(current, Unfinished(current, "NamespaceRemovalDeadlineExceeded"));
            return null;
        }
        return current.StageAttempts == 0 && !current.DestructiveAttemptOutstanding ? await Write(current, current.IssueStage()) : current;
    }

    async Task<NamespaceRemovalStageOutcome?> ExecuteStage(NamespaceLifecycle current)
    {
        var remaining = (current.Deadline ?? clock.GetUtcNow()) - clock.GetUtcNow();
        if (remaining <= TimeSpan.Zero)
        {
            await Write(current, Unfinished(current, "NamespaceRemovalDeadlineExceeded"));
            return null;
        }
        Task<NamespaceRemovalStageOutcome>? providerEffect = null;
        try
        {
            var effect = ObserveEffect();
            if (ShouldEndTurn(current, effect))
            {
                // End the owner's turn, so a grain this effect waits for can have its own call to the owner answered.
                inFlight!.Hold(current, effect);
                return null;
            }
            return await Conclude(current, await effect.WaitAsync(remaining, clock));
        }
        catch (TimeoutException)
        {
            // WaitAsync never cancels the provider task. A checkpoint that is not reissuable preserves its intent, and a
            // new tick must not overlap it; a reissuable one is retried only after the failed attempt's retry delay.
            if (!NamespaceRemovalStages.IsReissuable(current.Stage) && (providerEffect, eventStore) is ({ } running, { } store))
            {
                abandonedEffects?.Track((store, current.Namespace, current.OperationId, current.Stage), running);
            }
            await Write(current, Unfinished(current, "NamespaceRemovalOutcomeUnknown"));
        }
        return null;

        async Task<(NamespaceRemovalStageOutcome Outcome, Exception? Error)> ObserveEffect()
        {
            try
            {
                providerEffect = execute(current);
                return (await providerEffect, null);
            }
            catch (Exception error)
            {
                // Also observe failures arriving after the observation deadline, without advancing a stale checkpoint.
                return (NamespaceRemovalStageOutcome.Completed, error);
            }
        }
    }

    async Task<NamespaceRemovalStageOutcome?> Conclude(NamespaceLifecycle current, (NamespaceRemovalStageOutcome Outcome, Exception? Error) result)
    {
        if (result.Error is null) return result.Outcome;
        var failed = current.DestructiveAttemptOutstanding && !NamespaceRemovalStages.IsReissuable(current.Stage)
            ? current.RequireRecovery("NamespaceRemovalOutcomeUnknown")
            : current.FailAttempt("NamespaceRemovalFailed", clock.GetUtcNow());
        await Write(current, failed);
        ReportFailure(current, result.Error);
        return null;
    }

    /// <summary>
    /// Reports the failure behind a failed checkpoint by exception type only, because a provider or connection error
    /// message can carry connection details. Diagnostics never block the lifecycle transition, which is written first.
    /// </summary>
    /// <param name="current">The lifecycle whose checkpoint failed.</param>
    /// <param name="error">The failure; only its type names are reported.</param>
    void ReportFailure(NamespaceLifecycle current, Exception error)
    {
        try
        {
            logger?.NamespaceRemovalEffectFailed(current.Namespace, current.Stage, current.OperationId, ExceptionTypes(error));
        }
        catch (Exception logFailure) when (logFailure is not OutOfMemoryException)
        {
            // A failing logger must not change the outcome of the removal.
        }

        static string ExceptionTypes(Exception error)
        {
            var types = new List<string>();
            var pending = new Queue<Exception>([error]);
            while (pending.Count > 0 && types.Count < 16)
            {
                var next = pending.Dequeue();
                types.Add(next.GetType().FullName ?? next.GetType().Name);
                if (next is AggregateException aggregate)
                {
                    foreach (var inner in aggregate.InnerExceptions) pending.Enqueue(inner);
                }
                else if (next.InnerException is { } inner)
                {
                    pending.Enqueue(inner);
                }
            }
            return string.Join(" <- ", types);
        }
    }

    NamespaceLifecycle Unfinished(NamespaceLifecycle current, string code) => NamespaceRemovalStages.IsReissuable(current.Stage)
        ? current.FailAttempt(code, clock.GetUtcNow())
        : current.RequireRecovery(code);

    async Task<NamespaceLifecycle?> Write(NamespaceLifecycle previous, NamespaceLifecycle next) =>
        await storage.TryWrite(previous.Namespace, previous.Revision, next) ? next : null;
}
