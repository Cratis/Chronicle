<!-- cratis-ai-managed: skills/cratis-arc-invoke-command/references/csharp.md -->
# C#: invoke an existing command

In an Arc host (`builder.AddCratisArc()` and `app.UseCratisArc()` for ASP.NET Core), inject `Cratis.Arc.Commands.ICommandPipeline`. The command and its handler must be discoverable in that host. Names in examples are illustrative.

```csharp
using Cratis.Arc.Commands;

public class DockImporter(ICommandPipeline pipeline)
{
    public async Task Import(string code, CancellationToken token)
    {
        var result = await pipeline.Execute(new RegisterDock(code), token);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Dock registration failed: {result.CorrelationId}");
        }
    }
}
```

When the caller reads what the command returns, use the typed form; untyped `Execute` gives no typed `Response`:

```csharp
var result = await pipeline.Execute<DockId>(new RegisterDock(code), token);
if (result.IsSuccess)
{
    var dockId = result.Response;
}
```

The argument order is fixed: command, then optional `IServiceProvider`, then optional `ValidationResultSeverity`, then the optional `CancellationToken` last. `using Cratis.Arc.Commands;` is required for the token overloads. Omit the token when the caller has none; do not invent one.

Await each execution before recording success. Let `Execute` create and dispose its scope unless the command needs existing scoped dependencies. A scope is not a tenant or identity grant.

## Invocation choices

- **Preflight:** `await pipeline.Validate(command, token)` authorizes and checks without executing the handler. Recheck the result of execution; validation reserves nothing.
- **Several changes as one unit:** each `Execute` runs exactly one command, and the pipeline has no call that takes several. Separate top-level executions are not an atomic batch: a later refusal does not undo an earlier commit. With the Arc–Chronicle integration enabled, return the events that must commit together from one outer command, within one event store, namespace, and event sequence, instead of making several top-level calls; standalone Arc gives no such guarantee. Chronicle rollback does not undo a successful immediate append, an earlier explicit commit, or an external write. External work can be compensated separately.
- **Typed response:** `var r = await pipeline.Execute<DockId>(command, token);` Read `r.Response` only on success. No payload produces `default(TResult)`; if absence must differ from zero, use an untyped execution and inspect `r.ResponsePayload` on that result. A non-null incompatible payload throws `InvalidCastException`; request the client payload, not the handler’s event or tuple.
- **Existing dependencies:** `await pipeline.Execute<DockId>(command, scopedServices, token)`; the same provider position works with untyped `Execute` and `Validate`. Never pass the root provider; the caller owns disposal.
- **Trusted job context:** with `ICurrentPrincipalOverride` (Arc authorization) and `ITenantScope` (Arc tenancy), enter `using var identity = principals.BeginScope(trustedPrincipal);` and `using var tenancy = tenants.Begin(authorizedTenant);` before resolving tenant-dependent services. Do not derive either grant from input. `ISystemExecution` (`Cratis.Arc.Authorization`) is the higher-level identity route: `using (system.AsSystem("dispatcher")) { … }` for a system actor with exactly those roles, or `As(trustedPrincipal)`; it applies only where there is no HTTP request. See `cratis-arc-authorize-request` for choosing the actor.
- **Severity:** `await pipeline.Validate(command, ValidationResultSeverity.Information, token)` blocks warnings and errors. `Execute` takes the same threshold (`Cratis.Arc.Validation`); normally omit it. Without a command policy only errors block by default; a blocking policy caps the caller threshold and also blocks unknown severity.
- **Cancellation:** the token overloads are extension methods in `Cratis.Arc.Commands`. Pass the job/request token last, after any provider and severity. They forward it to `ICommandPipelineWithCancellation`; a custom plain pipeline falls back to the tokenless method. Handle cancellation or other thrown exceptions as well as returned failures; a timeout is not evidence of rollback.
- **Remote host:** `using var reply = await client.PostAsJsonAsync(executionUrl, command, token);` Use the published route, or append `/validate` for preflight. Inspect status and envelope, including on non-2xx. Normally success → 200, denied → 403, invalid → 400, retryable fault → 503, other fault (including missing handler) → 500. Exception mappings can override status. `X-Allowed-Severity` accepts integers 0–3 (unknown through error); the server may ignore or cap it.

## Not supported in this SDK

- Named or raw JSON dispatch through `ICommandPipeline`: bind to the declared command type first, or POST to the owning host. Do not resolve arbitrary CLR types from user input.
- A tenant/principal override argument on `Execute`: use the trusted ambient scopes above.

## Classify a failure before using the response

`IsSuccess` is `IsAuthorized && IsValid && !HasExceptions`; `IsValid` alone does not establish success. Tell the failures apart, because each needs a different reaction:

| Check | Meaning |
| --- | --- |
| `!IsAuthorized` | Authorization did not succeed; inspect `AuthorizationFailureReason` privately. Use `GetRefusal()` to distinguish a recognized denial from an unclassified failure. |
| `!IsValid` | The input or a rule was rejected; read each finding’s `Reason`, `Members` and `ReasonDetail`. |
| `IsRetryable` | A temporary refusal: send the same command again after `RetryAfter` when it is set (at most one hour), with bounded attempts. It is false when a permanent failure accompanies the refusal, when the command already committed a write or its commit outcome is unknown, and when operations that ran were not fully compensated. In the last two cases reconcile before sending the command again. |
| `IsMissingHandler` | No handler is registered. A deployment fault, not a domain refusal. |
| `HasExceptions` | Inspect `ErrorCode`, `ExceptionMessages` and `ExceptionStackTrace` privately; log the correlation ID, not raw diagnostics to the client. |

`result.GetRefusal()` returns a typed `CommandRefusal` for an authorization, constraint or rule refusal and `null` for success or a failure it cannot classify, including configuration faults and malformed inputs. Branch on it and on the typed validation data, not on rendered message text. Do not automatically retry a confirmed authorization denial with the same principal and grants. For returned reactor commands, see Replay and returned work in the C# reference of `cratis-chronicle-react-to-fact`.

An ordinary nested Chronicle command joins the outer command's transaction even when it uses a different DI scope. A successful child result is not a commit; a later outer refusal or fault discards the child's pending events. Await the child and inspect and propagate failure. Use one outer command when the effects must be atomic; use separate top-level executions when they are independent. In a pipeline spec, let the child succeed, then refuse the outer command and assert that no child event persisted rather than checking only the child result. `Recovery` and `OperationOutcomes` are server-side observations and are not part of the HTTP response.

## Execute a command once per occurrence effect

For a leased Chronicle occurrence, inject `IOccurrenceCommandExecutor` from `Cratis.Arc.Chronicle.Occurrences` instead of calling `ICommandPipeline`. Call `var receipt = await executor.Execute(command, occurrence, effectName, systemRoles, token);` outside any running command. Give each effect a distinct name inside the occurrence and keep it stable across every redelivery and attempt of the occurrence. The executor establishes system identity with only the roles supplied (none by default), selects the occurrence's tenant and checks that the event-store namespace matches. The kernel must support effect receipts: the receipt and returned events commit together. Inspect `receipt.Disposition` (Recorded, AlreadyRecorded or Failed), not just its optional `CommandResult`. Redeliver the occurrence to verify that a committed command does not append again.

- The executor reads any stored receipt for the effect key before running the command. After an unknown or lost outcome, recover by calling `Execute` again with the same occurrence and effect name; never re-run the command another way.
- On `AlreadyRecorded`, answer from the returned `Outcome` and `Response` (the stored values), not from a recomputed result; `CommandResult` is null in that case.
- The effect key is the same for every attempt and lease epoch, and an old lease does not stop a stale attempt's commit. The receipt alone deduplicates the Chronicle write; an external call is protected only by a receiver that honours the key.
- A validation-rule or constraint refusal writes a `Refused` receipt (disposition `Recorded`). Every later delivery of that effect returns `AlreadyRecorded` with the stored refusal and does not run the command, even after the cause is fixed. To authorize another execution once the cause is fixed, run it under a new effect name.
- Authorization, concurrency, malformed-input and execution failures write no receipt (`Failed`, `receipt.IsSettled == false`). Throw from the occurrence handler so the occurrence is redelivered.
- An external call made by the command is outside the transaction: a crash before the commit, or a concurrent attempt, runs it again. Pass `occurrence.EffectKey(effectName).Value` (stable across attempts and leases) to a receiver that accepts an idempotency key, for example as a command property, instead of building a key from business data.

| Exception | Cause | Do |
| --- | --- | --- |
| `OccurrenceCommandCannotRunInsideCommand` | The executor was called while a command was running | Call it from the occurrence handler. |
| `OccurrenceCommandCannotCommitEarly` | The command called an aggregate root's `Commit()` | Let the executor commit; do not commit in the handler. |
| `OccurrenceCommandCannotCompleteStreams` | The command returned a stream completion | Complete the stream in a separate step. |
| `OccurrenceCommandNamespaceMismatch` | The event store resolved a different namespace than the occurrence's | Fix the tenant-to-namespace mapping. |
| `OccurrenceCommandAppendedImmediately` | The command appended directly to an event sequence | Events exist without a receipt, so redelivery would repeat them: return the events from the command instead. |
| `OccurrenceCommandReceiptNotCommitted` | The commit reported no effect receipt | Treat it as failed and investigate before redelivery; any events were committed without a receipt. |

## Map a known integration refusal

Implement `Cratis.Arc.Commands.ICommandExceptionMapper`: `bool TryMap(CommandContext context, Exception exception, out CommandResult? result)` (`[NotNullWhen(true)]` on `result`). Arc discovers mappers via `IInstancesOf<ICommandExceptionMapper>` in the command scope; the first mapper returning `true` wins. Preserve `context.CorrelationId` and return a failed result so execution scopes roll back pending work. Match by exception type, never by parsing the message. For exceptions the mapper does not own, return `false` and set the result to null; if none accept, Arc uses its default exception handling. Authorization-denial exceptions become unauthorized before any mapper runs; a mapper that throws fails the command. Make only a user-correctable refusal a validation result. Decline transport and infrastructure faults so they remain exceptional. Verify mapped refusal and exceptional fallback through the pipeline, with no pending events committed in either case.

For a reactor follow-up, return `Invoke.Command(new RegisterDock(code))` (`Cratis.Arc.Chronicle.Reactors`) rather than dispatching independently. `[ExecuteCommandsAsSystem("dispatcher")]` on the reactor class gives returned commands a system actor with those roles; it does not cover a manual `ICommandPipeline.Execute` in a handler. A manual call (only when the handler must inspect the full result) needs its own trusted identity scope and a replay decision: `[OnceOnly]` or a `[Replay]` handler for that event, otherwise analyzer ARCCHR0006 warns because replay would run the command again. Throw on an unsuccessful result so the event is not acknowledged. For filter, scope and result examples see [Pipeline extensions](csharp-extensions.md).
