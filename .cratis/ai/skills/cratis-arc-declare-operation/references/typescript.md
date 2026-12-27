<!-- cratis-ai-managed: skills/cratis-arc-declare-operation/references/typescript.md -->
# Declare provider work in a Node command

Use the server's `@cratis/arc.core` command pipeline, not a browser proxy. Names are illustrative. Suppose the provider can reserve a seat under a caller-supplied reservation ID and release only that reservation, whether or not the original call acknowledged it.

```ts
import { field } from '@cratis/fundamentals';
import { command, CommandOperation, serviceToken, type CommandOperationFailure } from '@cratis/arc.core';

interface Reservations {
    hold(id: string, seat: string, signal: AbortSignal): Promise<void>;
    release(id: string, signal: AbortSignal): Promise<void>;
}
const reservations = serviceToken<Reservations>('reservations');

class HoldSeat extends CommandOperation {
    readonly executeDependencies = [reservations] as const;
    readonly compensateDependencies = [reservations] as const;
    constructor(readonly id: string, readonly seat: string) { super(); }
    execute(signal: AbortSignal, provider: Reservations) {
        return provider.hold(this.id, this.seat, signal);
    }
    compensate(_failure: CommandOperationFailure, signal: AbortSignal, provider: Reservations) {
        return provider.release(this.id, signal);
    }
}

@command()
class ReserveSeat {
    @field(String) id!: string;
    @field(String) seat!: string;
    handle() { return new HoldSeat(this.id, this.seat); }
}
```

On the application builder, `builder.services.addSingleton(reservations, () => provider)` registers a factory for the application's provider (the builder takes a class or a factory, never a ready instance); `builder.add(ReserveSeat)` registers the command. No separate registration for `HoldSeat`. Calling `handle()` alone makes no reservation. Execute the command through the host to make the hold; no provider receipt is returned.

## Bind and compose declarations

- Both callbacks return `void` or `Promise<void>`. Omit `compensate` only if no reversal is available. Dependency lists default to empty; list each callback's tokens in its parameter order. Arc checks runtime function arity, so declare even unused signal/failure parameters and avoid defaults and rest parameters. Arc resolves **both** lists for the whole batch before the first call; a missing recovery service means nothing starts.
- For an optional set of holds, return `operations(...holds)` or `new CommandOperations(holds)` from `@cratis/arc.core`. The batch's `.values` is a frozen copy; `operations()` is empty and null members are invalid. A plain array is not a batch; proxy generation rejects bare operation-array declarations.
- When the client also needs data, `return tuple({ reservationId: this.id }, new HoldSeat(this.id, this.seat))` using `tuple` from core. Keep at most one client value. Controls and server response handlers run before operations. Operations run sequentially in declaration order; a throw or forward cancellation prevents later entries. Neither callback can feed another value back into response handling.
- Keep one flat command boundary: a nested command cannot return operations, a parent that attempted a nested command cannot declare them, and a callback cannot execute a nested command. Return a batch instead.

## Coordinate the commit

In a command integrated with `@cratis/arc.chronicle` via `builder.withChronicle(...)`, mark the event-source ID field with `@key()` from core and register the event type with the host. For example, return `tuple(new SeatReserved(this.seat), new HoldSeat(this.id, this.seat))` where `SeatReserved` is the registered event and `id` is the key. The response handler stages the event; `ChronicleCommandScope` participates when events are staged and completes the append after the hold. A known rejection allows release; a lost append acknowledgement does not. An immediate append is not enrolled by returning an operation.

Only for a low-level command with custom storage, supply per-command scope factories in `defineCommand({ ..., scopes: [...] })`. Each scope must satisfy `CommandOperationExecutionScope`. For a scope that makes no business writes:

```ts
const observeOnly = (): CommandOperationExecutionScope => ({
    isCommitParticipant: false,
    begin() {}, complete() {},
    getCommitDisposition: () => CommandCommitDisposition.NoCommit,
});
```

Both types come from core. For a deferred writer set `isCommitParticipant: true` on at most one scope. Open without committing in `begin(context)`; perform completion in `complete(context, result)`. `getCommitDisposition(context)` must report the storage boundary's actual state before entry and after completion, even when completion throws. Do not infer commitment from `result.isSuccess`.

## Recover and inspect

On failure with `CommandCommitDisposition.NoCommit` (no participant) or `NotCommitted` (known rejection), Arc calls available compensators in reverse entry order, **including the invocation that threw**. `Committed` suppresses reversal. `Unknown` or `Mixed` requires reconciliation, not an automatic reversal or retry.

The compensator's `failure` distinguishes the zero-based `invocationIndex`, `invocationCompleted` (execute returned), `isFailingInvocation` (this execute threw), `commitDisposition`, original `exceptionMessages`, and `source` (`CommandOperationFailureSource.ResponseHandling`, `Execution`, `Cancellation`, or `ScopeCompletion`). For instance, `failure.isFailingInvocation && !failure.invocationCompleted` still requires release by reservation ID: the provider may already have accepted it.

Recovery gets a fresh `AbortSignal`, shared across reversals. To change its 30,000 ms budget, set `commandCompensationTimeoutMs: 5000` in `ArcOptions` (integer 1–4,294,967,294). A slow callback must honor cancellation: the timeout doesn't forcibly interrupt it. A cleanup exception is recorded separately from the original failure.

On direct server results inspect `result.recovery?.status` (`CommandRecoveryStatus`): `NotNeeded` for no recovery work, `Completed` if every started entry's compensator returned (a return after the budget ran out still counts), `Incomplete` for outstanding work, `Suppressed` for committed work, `Indeterminate` for uncertain or mixed commitment after entry. Inspect `commitDisposition`, `startedCount`, `completedCount`, `compensatedCount`, `failedCompensationCount` and `uncompensatedCount` on that summary before deciding what to reconcile.

`result.operationOutcomes?.[0]` describes the first entry: `invocationIndex`, `operationType` (class name), `executionCompleted`, `compensation` and optional `compensationFailure`. `CommandOperationCompensation` distinguishes `NotNeeded`, `Completed`, `Failed`, `NotAvailable` (no callback), `BudgetExpired` (not entered because the budget was spent) and `Suppressed`. Neither observations field is HTTP JSON. Callback completion does not certify the provider's state.

## Prove behavior through the pipeline

```ts
import { CommandScenario } from '@cratis/arc.testing';

const scenario = CommandScenario.for(ReserveSeat);
scenario.services.addSingleton(reservations, fakeProvider);
try {
    const result = await scenario.execute({ id: 'request-7', seat: 'B3' });
    result.shouldHaveCompensatedOperation(HoldSeat);
} finally { await scenario.dispose(); }
```

For this case, make `fakeProvider.hold` record the hold **then throw**, and check that `release` removed that same ID, the command failed and the entry's `executionCompleted` is false. Separately assert `result.shouldHaveExecutedOperation(HoldSeat)` on success, `result.shouldHaveNoOperationInvocations()` on failed preflight, and `result.shouldHaveIndeterminateRecovery()` after uncertain commit. Exercise actual storage completion to distinguish known rejection, commitment and uncertainty; validation-only tests never execute holds.

## Not supported in this SDK

- Generated operation invokers and C# declaration analyzers — use explicit token arrays, runtime preflight and pipeline scenarios; keep return types visible to proxy generation. There is no `Planning` failure-source member: verify no entry on failed planning.
- Modeled system-ability invocation — bind a provider service and call it from the operation instead.
- Browser-side operations, receipt chaining and durable compensation retries — declare work on the Node server; when delivery or recovery must survive process failure, drive it from a committed fact instead.
