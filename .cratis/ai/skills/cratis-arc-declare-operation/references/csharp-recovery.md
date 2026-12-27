<!-- cratis-ai-managed: skills/cratis-arc-declare-operation/references/csharp-recovery.md -->
# C#: recovery, commit facts and pipeline specs

Arc records the zero-based invocation index immediately before entering `Execute`. A throw or cancellation stops later entries. On command failure with `NoCommit` (no business commit) or `NotCommitted` (known noncommit), Arc attempts compensation in reverse entry order, including the throwing invocation. `Committed` suppresses reversal. `Unknown` and `Mixed` require reconciliation, not a guess based on the exception.

For specialized recovery add a `CommandOperationFailure` parameter, e.g.:

```csharp
public Task Compensate(ISeatHolds holds, CommandOperationFailure failure, CancellationToken token)
{
    // A failed acknowledgement is not proof the hold was absent.
    return holds.Release(Id, token);
}
```

Use `failure.InvocationIndex` to identify the entry, `InvocationCompleted` to distinguish returned executions, and `IsFailingInvocation` to identify the failing one. `Source` classifies the original failure (`Planning`, `ResponseHandling`, `Execution`, `Cancellation`, `ScopeCompletion`); `CommitDisposition` and `ExceptionMessages` describe its observed commit facts and errors. Planning failures before entry have nothing to compensate.

Recovery has its own token. For example, `builder.Services.Configure<CommandOperationOptions>(o => o.CompensationTimeout = TimeSpan.FromSeconds(12));` changes the shared budget (default 30 seconds; positive, at most 4294967294 ms). The budget is cooperative. Before entering each available callback Arc checks the token; once it has expired, Arc skips that callback and records it as `BudgetExpired`. A callback that already started is awaited to the end, even past expiry. It is recorded as `Failed` if it threw (including an `OperationCanceledException` from honouring the token) or Arc detected a nested command attempt through the same host, and otherwise as `Completed`. Size the budget for the whole reverse chain; passing `CancellationToken.None` to a provider only stops that call observing Arc's budget, and later callbacks are still skipped once it has expired. A thrown compensator is recorded; earlier entries are still attempted within budget. There are no automatic retries. When recovery was required and did not end as `Completed`, Arc clears `IsRetryable` and `RetryAfter` on the result, even if a temporary refusal caused the failure: reconcile instead of sending the command again. Cleanup errors do not replace the original error.

## Pipeline specs

Use `Cratis.Arc.Testing` and import `Cratis.Arc.Testing.Commands`, `Cratis.Arc.Commands` and `Microsoft.Extensions.DependencyInjection`. Configure `holds` to record acceptance then throw, and `Release` to succeed:

```csharp
await using var scenario = new CommandScenario<ReserveSeat>();
scenario.Services.AddSingleton<ISeatHolds>(holds);
var result = await scenario.Execute(new ReserveSeat(id, seat));
result.ShouldHaveCompensatedOperation<HoldSeat>();
```

Assert the provider released **that ID** and the original failure remains. For success, use `result.ShouldHaveExecutedOperation<HoldSeat>()` (completed, not merely entered). For rejected validation or failed preflight use `result.ShouldHaveNoOperationInvocations()`. Scenario methods with the same names assert on its last result; `scenario.Operations` exposes its outcomes. `Validate` alone does not execute operations.

`result.Recovery` is a nullable `CommandRecoverySummary`. Inspect its `CommitDisposition` and `Status`: `NotNeeded`, `Completed` (every started entry's compensation recorded as `Completed`), `Incomplete` (at least one recorded otherwise, for example `Failed`, `NotAvailable` or `BudgetExpired`), `Suppressed` (known commit), `Indeterminate` (unknown/mixed). Assert `StartedCount`, `CompletedCount`, `CompensatedCount`, `FailedCompensationCount`, `UncompensatedCount` to distinguish entry, acknowledgement and cleanup. In the lost-acknowledgement test expect one started, zero completed and one compensated. For an uncertain commit after entry, expect `CommandRecoveryStatus.Indeterminate` and no release.

Each `result.OperationOutcomes` entry is a `CommandOperationOutcome` with `InvocationIndex`, `OperationType`, `ExecutionCompleted`, `Compensation` (`NotNeeded`, `Completed`, `Failed`, `NotAvailable`, `BudgetExpired`, `Suppressed`) with optional `CompensationFailure`, and `AfterCommit` with optional `AfterCommitFailure` (fixed text and the exception type, never its message). Test batch failure by recording provider calls: the throwing entry must be released before earlier ones, and unstarted entries never appear. Neither recovery property is an HTTP response field.

Arc fills both after every execution scope has completed, so a scope's `Complete` cannot read them. They exist only once Arc has planned the returned operations; if planning fails first (for example a missing dependency for any declared operation method), `Recovery` is null and `OperationOutcomes` is empty. An in-process caller of `ICommandPipeline.Execute` gets them on the returned result. For a command received over HTTP, the server-side record is Arc's log: when recovery runs and logging is enabled, Arc attempts an Information entry `Command {CorrelationId} operation recovery: commit {CommitDisposition}, status {RecoveryStatus}, …`, and a Warning for each thrown compensator. That log is best-effort and aggregate, and an HTTP caller can reuse a correlation ID, so use it only for diagnostic correlation. For reliable UI status, execute in process and store `result.Recovery` under an application-owned invocation ID. A record written from inside `Compensate` cannot report `Suppressed`, `Indeterminate`, `NotAvailable` or `BudgetExpired`, because no callback runs in those cases.

## Custom execution scope

When a command's `Handle` return type can contain an operation, Arc checks every discovered execution scope before any scope begins: each must implement `ICommandOperationExecutionScope`, and at most one may report `IsCommitParticipant => true`. Otherwise the command fails with `InvalidCommandOperation` before filters, `Handle` or any operation run. Commands whose `Handle` cannot return an operation are not checked. With Chronicle configured, its transactional scope is already the commit participant, so a scope that commits other storage is neither a valid second participant nor an honest nonparticipant: derive that state from the committed events, or move the write out of the command. For a purely observational scope the contract can be as small as:

```csharp
public sealed class ObservationScope : ICommandOperationExecutionScope
{
    public bool IsCommitParticipant => false;
    public void Begin(CommandContext context) { }
    public Task Complete(CommandContext context, CommandResult result) => Task.CompletedTask;
    public CommandCommitDisposition GetCommitDisposition(CommandContext context) => CommandCommitDisposition.NoCommit;
}
```

For the single storage scope, set `IsCommitParticipant` to a stable `true`. `Begin` must leave resources cleanable on partial failure without committing. Report `NotCommitted` while deferred; an early committed, mixed or unknown observation can block entry. `Complete` must respect command failure. Even if completion throws, report actual provider facts; a later scope failure cannot erase a known commit. Keep recovery dependencies usable after completion, obtaining fresh provider resources if necessary without losing tenant context. Test known rejection, confirmed commit followed by failure, and ambiguous commit against the real store.
