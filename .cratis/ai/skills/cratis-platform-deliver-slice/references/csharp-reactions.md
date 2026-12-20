<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/csharp-reactions.md -->
# Reactions of a slice in C#

## Contents

- Reactions
  - Returning commands or injecting the pipeline
  - Draining a to-do list


## Reactions

```csharp
[ExecuteCommandsAsSystem("permit-office")]
public class PermitNotifications : IReactor
{
    public Task<NotifyHolder> Handle(PermitIssued @event, EventContext context) =>
        Task.FromResult(new NotifyHolder(context.EventSourceId, @event.Plate));
}
```

- A class implementing `IReactor` is discovered; each method whose first parameter is an event type is a
  handler, optionally with `EventContext`.
- **Follow-up command.** Return it as `Task<TCommand>`. A synchronous bare command is not a recognised
  return type and the handler is skipped (CHR0054). Return `IEnumerable<object>` for several commands,
  or events and commands together: all events are appended as one batch first, then commands run in order
  and stop at the first failure. Nothing is rolled back across them.
- **Expected refusal.** Return `Invoke.Command(cmd)` (a `CommandInvocation`) and chain
  `.OnRefused(selector, refusal => compensatingEvent)` or `.Acknowledge(selector)`. Selectors:
  `Refused.ByValidation`, `Refused.ByConstraint("Name")`, `Refused.ByAnyConstraint`,
  `Refused.ByAuthorization`, `Refused.Any` (validation and constraints, never authorization). The first
  matching branch wins. An unhandled refusal fails the partition.
- **System roles.** `[ExecuteCommandsAsSystem("role", ...)]` on the reactor class runs its returned
  commands as a system actor with those roles. It does not cover a command executed by hand through an
  injected `ICommandPipeline`.
- **Once-only.** `[OnceOnly]` on the class excludes the reactor from replay. On a method it skips only
  that handler during replay. Neither stops recovery from redelivering after a failure, which reruns
  commands that already succeeded, so keep follow-ups idempotent.
- Received facts from another event store: `cratis-chronicle-publish-contract` (where installed). A job, import or webhook
  executing an existing command: `cratis-arc-invoke-command` (where installed).

### Returning commands or injecting the pipeline

- Default: return the commands, as above. Chronicle tracks the delivery, and a failed command fails the
  partition, which recovery retries within its retry budget.
- Inject `ICommandPipeline` only when the handler must act on each command's result, as when it drains a
  list in which one refused item must not stop the others. A returned batch cannot do that: it stops at
  the first refusal, including one that `.Acknowledge(...)` or `.OnRefused(...)` handled.
- With an injected pipeline the handler owns the outcome. Check every `CommandResult` and throw for a
  result that must not pass silently; a result nobody checks is a lost failure.

### Draining a to-do list

An automation that acts on everything that is due keeps a read model of pending work and sweeps it when
its trigger arrives. `PermitValiditySet(DateTimeOffset ValidUntil)` is the event that gives a permit its
end date.

```csharp
[ReadModel]
[FromEvent<PermitValiditySet>]
[RemovedWith<PermitRevoked>]
[RemovedWith<PermitExpired>]
public record PermitDueForExpiry(PermitId Id, DateTimeOffset ValidUntil);

[ReadModel]
[Passive]
[FromEvent<PermitValiditySet>]
[RemovedWith<PermitRevoked>]
[RemovedWith<PermitExpired>]
public record PendingPermit(PermitId Id, DateTimeOffset ValidUntil);

[Command]
public record ExpirePermit(PermitId Permit, DateTimeOffset AsOf)
{
    public const string NothingToExpire = nameof(NothingToExpire);
    public const string StillValid = nameof(StillValid);

    public Result<PermitExpired, ValidationResult> Handle(PendingPermit? permit)
    {
        if (permit is null)
            return ValidationResult.Error("There is no permit to expire", reasonDetail: NothingToExpire);
        if (permit.ValidUntil > AsOf)
            return ValidationResult.Error("The permit is still valid", reasonDetail: StillValid);
        return new PermitExpired();
    }
}

public class PermitExpiry(IMongoCollection<PermitDueForExpiry> due, ICommandPipeline commands) : IReactor
{
    [OnceOnly]
    public async Task Sweep(DayStarted @event)
    {
        var permits = await due.Find(permit => permit.ValidUntil <= @event.OccurredAt).ToListAsync();
        foreach (var permit in permits)
        {
            var result = await commands.Execute(new ExpirePermit(permit.Id, @event.OccurredAt));
            if (!result.IsSuccess && !IsNoLongerDue(result)) throw new PermitExpiryFailed(permit.Id);
        }
    }

    static bool IsNoLongerDue(CommandResult result) =>
        result.IsAuthorized && !result.HasExceptions &&
        result.ValidationResults.All(validation =>
            validation.Reason == ValidationResultReason.Rule &&
            validation.ReasonDetail is ExpirePermit.NothingToExpire or ExpirePermit.StillValid);
}

public class PermitExpiryFailed(PermitId permit) : Exception($"Could not expire permit '{permit}'.");
```

- The to-do read model is opened by one event and removed by every event that closes the work. Miss one
  closing event and finished work stays on the list.
- The list only nominates candidates. It can lag, and a retried sweep meets items it already handled. The
  command decides again from its own decision read (`PendingPermit`) and refuses what is gone or not due.
- The command takes the cutoff from the clock event (`AsOf`) and never reads the wall clock, so the list
  and the decision use the same cutoff. A permit whose end date moved past that cutoff is refused on this
  sweep even when the sweep runs late.
- A permit the list did not yet contain when the sweep ran is not expired by it. It waits for the next
  clock event.
- Only those two refusals mean "nothing to do". The command marks each with its own `reasonDetail`, and
  the reactor continues only when every validation result is one of them; it matches the marker, never the
  message.
- Throw on every other unsuccessful result, so the partition fails and stays visible. That
  includes a decision read that changed under the command, a constraint violation, a failed validator, an
  unauthorized result and an exception. A changed read and a constraint violation arrive as validation
  results too, so "not valid" alone does not mean stale.
- Recovery retries a failed sweep within its retry budget, and a retried sweep runs from the start.
  Commands that already succeeded are not rolled back, which is why the recheck in the command is
  required. A partition that keeps failing at the same event is quarantined and is not retried again
  until an operator clears it (`cratis-chronicle-inspect-observer` where installed).
- `[OnceOnly]` keeps a replay from sweeping again for every historical trigger.
- The reactor has no caller. If the command requires a role, an injected pipeline does not get one from
  `[ExecuteCommandsAsSystem]`; give it a trusted principal as described in `cratis-arc-invoke-command` (where installed).
- The list is read from the store that holds the read model; use the application's own read for a store
  other than MongoDB.
