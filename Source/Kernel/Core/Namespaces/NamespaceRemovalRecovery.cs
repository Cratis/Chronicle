// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Drives persisted removal checkpoints without reissuing destructive work whose outcome is unknown.
/// The owner must install its durable wake before persisting Closing and call this driver on activation and wake.
/// </summary>
/// <param name="storage">The lifecycle storage outside the namespace database.</param>
/// <param name="execute">The effect for one checkpoint; completion must acknowledge the underlying operation, not just its dispatch.</param>
/// <param name="clock">The clock used for the persisted, whole-attempt deadline.</param>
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
    TimeProvider clock)
{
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
            if (IsWaiting(current))
            {
                await ContinueWaitingAttempt(current);
                return await storage.Get(name);
            }
            current = await RecoverInterruptedAttempt(current);
            if (current is null) return await storage.Get(name);
            if (current.Status != NamespaceLifecycleStatus.Closing || current.RetryAt > clock.GetUtcNow()) return current;
            current = await Write(current, current.BeginAttempt(clock.GetUtcNow()));
            if (current?.Status == NamespaceLifecycleStatus.Closing) await RunAttempt(current);
            return await storage.Get(name);
        }
        finally
        {
            _running = false;
        }
    }

    static bool IsWaiting(NamespaceLifecycle current) =>
        current.AttemptInProgress && !current.DestructiveAttemptOutstanding && NamespaceRemovalStages.IsReissuable(current.Stage);

    static string WaitingCode(NamespaceRemovalStage stage) => stage == NamespaceRemovalStage.SettleReactions
        ? "NamespaceReactionsNotSettled"
        : "NamespaceGrainsStillActive";

    async Task ContinueWaitingAttempt(NamespaceLifecycle current)
    {
        // A checkpoint that waited for work outside the owner's turn is issued again within its attempt, until the
        // attempt's deadline. The reissue is a compare-and-swap, binding it to this exact operation and incarnation.
        if (current.Deadline is null || current.Deadline <= clock.GetUtcNow())
        {
            var code = current.LastFailure.Length > 0 ? current.LastFailure : "NamespaceRemovalDeadlineExceeded";
            await Write(current, current.FailAttempt(code, clock.GetUtcNow()));
            return;
        }
        var reissued = await Write(current, current.ReissueStage());
        if (reissued is not null) await RunAttempt(reissued);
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

    NamespaceLifecycle AfterStage(NamespaceLifecycle current, NamespaceRemovalStageOutcome outcome) => outcome switch
    {
        NamespaceRemovalStageOutcome.Waiting => current.DeferStage(WaitingCode(current.Stage)),
        NamespaceRemovalStageOutcome.RequiresDeactivation => current.ReturnToStage(NamespaceRemovalStage.Deactivate, "NamespaceDataRemainsAfterDrop"),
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
        try
        {
            var (outcome, error) = await ObserveEffect(current).WaitAsync(remaining, clock);
            if (error is null) return outcome;
            var failed = current.DestructiveAttemptOutstanding && !NamespaceRemovalStages.IsReissuable(current.Stage)
                ? current.RequireRecovery("NamespaceRemovalOutcomeUnknown")
                : current.FailAttempt("NamespaceRemovalFailed", clock.GetUtcNow());
            await Write(current, failed);
        }
        catch (TimeoutException)
        {
            // WaitAsync never cancels the provider task. A checkpoint that could delete by name preserves its intent and
            // requires an operator, since a late effect could land on a newer incarnation; a checkpoint that only reads
            // or requests is retried after the failed attempt's retry delay.
            await Write(current, TimedOut(current));
        }
        return null;
    }

    NamespaceLifecycle TimedOut(NamespaceLifecycle current) => NamespaceRemovalStages.MayOverlapAnUnfinishedIssue(current.Stage)
        ? current.FailAttempt("NamespaceRemovalOutcomeUnknown", clock.GetUtcNow())
        : current.RequireRecovery("NamespaceRemovalOutcomeUnknown");

    NamespaceLifecycle Unfinished(NamespaceLifecycle current, string code) => NamespaceRemovalStages.IsReissuable(current.Stage)
        ? current.FailAttempt(code, clock.GetUtcNow())
        : current.RequireRecovery(code);

    async Task<(NamespaceRemovalStageOutcome Outcome, Exception? Error)> ObserveEffect(NamespaceLifecycle current)
    {
        try
        {
            return (await execute(current), null);
        }
        catch (Exception error)
        {
            // Also observe failures arriving after the observation deadline, without advancing a stale checkpoint.
            return (NamespaceRemovalStageOutcome.Completed, error);
        }
    }

    async Task<NamespaceLifecycle?> Write(NamespaceLifecycle previous, NamespaceLifecycle next) =>
        await storage.TryWrite(previous.Namespace, previous.Revision, next) ? next : null;
}
