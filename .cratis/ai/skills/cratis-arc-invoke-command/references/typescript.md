<!-- cratis-ai-managed: skills/cratis-arc-invoke-command/references/typescript.md -->
# Execute through the command pipeline

Names are illustrative. Use the owning Node ESM application's `app.server` from `@cratis/arc.core`. Register the decorated command and its dependencies before building the host, e.g. `builder.add(ReserveSlot); const app = await builder.build();`. Reuse that server; the host owns `app.dispose()`.

```ts
import { Severity, type ExecutionContext } from '@cratis/arc.core';

// The job has already authenticated its principal and checked tenant membership.
const context: ExecutionContext = {
    correlationId: job.correlationId, principal: job.principal, tenantId: job.tenantId,
    signal: job.signal, allowedSeverity: Severity.Warning
};
const reservation = new ReserveSlot(job.slotId);
const result = await app.server.execute(reservation, context);
if (!result.isSuccess) {
    recordRefusalOrFault(result); // classify as below; don't mark the item done
} else {
    recordCompletion(result.correlationId);
    if (typeof result.response === 'number') recordReceipt(result.response); // zero is valid
}
```

Direct calls trust the supplied identity, tenant and severity, not HTTP authentication or tenant admission. `principal` and `tenantId` may be `undefined` when legitimately absent. `connectionId` and `remoteAddress` are optional trusted transport metadata. Forward an existing signal or use `AbortSignal.timeout(5_000)` for a job deadline. Treat a rejected promise separately from a returned failure; neither cancellation nor an absent acknowledgment proves nothing was written.

- **Binding:** `execute` encodes the instance and runs ordinary binding. For wire-shaped input use `await app.server.executeCommand('Scheduling.ReserveSlot', { slotId }, context)` instead. Use the registered namespace-qualified name (bare name when no namespace); unknown names and unresolved or ambiguous instance lookup can reject before a result exists.
- **Preflight:** `await app.server.validate(reservation, context)` or `await app.server.validateCommand(name, input, context)` returns a command result after authorization, binding, filters and validation, without `provide`, `handle` or execution scopes. Execute only on a separate decision, not as a guaranteed second phase.
- **Severity:** results at or below `allowedSeverity` are removed where severity filtering applies. `Severity.Warning` normally allows warnings; `Severity.Information` blocks them. Direct calls can even allow `Severity.Error`; never derive that setting from untrusted input. HTTP `X-Allowed-Severity` accepts `0`–`2`, defaults to Warning and caps `3` at Warning.
- **Across services:** POST JSON to the published route (`fetch(url, { method: 'POST', headers, body: JSON.stringify(input), signal })`, with authenticated headers including JSON content type); POST the same body to `url + '/validate'` only for preflight. In-process HTTP adapters can use `await app.server.handle(request)`. Check status and the envelope, handling network, authentication and non-envelope responses separately.

## Interpret a result

`CommandResult<T>` describes an optional `response`, but direct methods return `CommandResult` (unknown payload). Narrow it against the declared contract; a successful void command needs no payload. `isValid` means no remaining findings, not permission or success. HTTP normally returns 200 on success, 403 on denial, 400 on validation, 503 when `isRetryable` is set and 500 on faults.

- If `!result.isAuthorized`, use `authorizationFailureReason` only if safe for this audience. Do not retry unchanged credentials.
- Inspect `validationResults`: `members`, `reason`, `severity`, `message`, optional `reasonDetail`, `messageArguments` and `state`. For Chronicle `constraintViolation`, resolve the conflict (`reasonDetail` identifies the constraint); for `concurrencyViolation`, reload before reconsidering (`state` carries expected/actual sequence numbers and event source ID).
- If `result.hasExceptions`, retain `correlationId` with `exceptionMessages` and `exceptionStackTrace` in protected diagnostics, not client prose. Optional backend `recovery?.commitDisposition`, `recovery?.status` and recovery counts, plus `operationOutcomes` (per-operation execution/compensation), inform reconciliation; they are not wire payloads or success predicates.

| Stage | If it stops |
| --- | --- |
| Authentication, tenant selection/membership | 401, or 400 missing required tenant / 403 nonmember |
| Parse, declared authorization, bind, request authorization | malformed request 400 or denial 403 |
| Context resolution and global authorization filters | resolution failure or denial; handler does not run |
| Global filters, validation and definition filters | findings 400, filter exceptions 500 |
| Provide and handle, response handling and operations | classify the returned outcome; do not use a failed response |

## Extend the pipeline

- **Trusted context facts:** register a DI provider token with `builder.addCommandContextValuesProvider(token)` (option: `commandContextValuesProviders`). Its `provide(command)` can return a record or map, synchronously or asynchronously, e.g. `{ dispatchRegion: trustedRegion }`. Read `context.values.get('dispatchRegion')`; later providers replace keys case-insensitively.
- **Build filter results:** `return unauthorizedCommandResult(context, 'Access denied')` for denial; `return commandFilterResult(context, { validationResults: [ValidationResult.error('Slot unavailable', { members: ['slotId'] })] })` for a finding. These public helpers preserve correlation and compute verdicts. Return nothing to continue; the pipeline merges fragments, applies severity and stops on failure. Don't set `isSuccess` by hand.
- **Execution scope:** `builder.addCommandExecutionScope(() => new ReservationScope())` (option `commandExecutionScopes`): implement `begin(context)` and `complete(context, result)`; complete according to the verdict. A scope participating in command operations must also report `isCommitParticipant` and authoritative `getCommitDisposition(context)` even after failure.
- **Access versus ordinary filters.** Implement `AuthorizationCommandFilter` for access or `CommandPipelineFilter` for ordinary refusals; both implement `onExecution(context)` and may return a result fragment or nothing. Register classes with `@authorizationCommandFilter()` or `@commandPipelineFilter()` and `builder.add()`/`discover()`. For an explicit scoped or transient service token, call `addAuthorizationCommandFilter(token)` or `addCommandPipelineFilter(token)`. Authorization runs before ordinary filters and validation on both execute and `/validate`. Within each group, options (`authorizationCommandFilters` / `commandPipelineFilters`) run before explicit registrations, then discovered or added classes. A low-level definition's `filters` is a per-command validation hook, not a global filter.
- **Wrap command execution.** Use `builder.addCommandExecutionRunner((context, execute) => ...)` (option `commandExecutionRunner`) for ambient per-command state such as `AsyncLocalStorage`: run and return `execute()` inside your boundary, e.g. `(context, execute) => storage.run(value, execute)`. Authorization, input parsing, command context creation (`commandFactory` and context values providers) and global pipeline filters run before runners, so ambient state a runner sets is not visible to them; validators, a `defineCommand`'s own `filters`, `provide()`, `handle()`, execution scopes and response processing run inside them. On the validate-only route runners still wrap the validators, while `provide()`, `handle()` and execution scopes never start. The `commandExecutionRunner` option is outermost, then builder runners wrap in registration order. A runner is not a commit participant for operations.
- **Consume a returned effect.** Implement `CommandResponseValueHandler` with `canHandle(context, value)` and `handle(context, value)`. Register with `@commandResponseValueHandler()` and `builder.add()`/`discover()`, or call `addCommandResponseValueHandler(token)` for a registered service (`commandResponseValueHandlers` on `ArcServer`). Arc flattens branded tuples and `response(...)` branches, not arrays; every accepting handler runs in deterministic name order. Keep at most one unhandled value for the client response. A handler can refuse, not supply a client response.

Spec the refusal through the command pipeline: for a verified caller denied by the authorization filter, assert the denied result and no handler effect. For an allowed caller with invalid input, assert the ordinary filter's refusal and again no handler effect. Include an accepted input to prove execution is actually wired.

## Nested Chronicle commands

With Chronicle configured, `await app.server.execute(child, context)` inside an executing command joins staged returned and aggregate-applied events for the same tenant, correlation and event store. Inspect the child's verdict and propagate refusal. Only the successful outer command sends the batch; even an ignored child failure discards staged events. Immediate SDK appends, low-level Chronicle commands and external writes are outside that batch. Do not dispatch from a command operation or return operations from a parent that attempted nested dispatch.

## Reactors that return commands (Chronicle)

Return an Arc `@command()` instance or a non-empty array of commands only. Arc executes each through its full command pipeline. Returned commands run without a principal; decorate the reactor with `@executeCommandsAsSystem('role', …)` (`@cratis/arc.chronicle`) when a command requires authorization. Commands run in order; the first refused or failed command throws and fails the delivery, so later commands do not run. See `cratis-chronicle-react-to-fact` (in `cratis/chronicle`) for handler matching and replay declarations; handlers receive parsed JSON content, not event-class instances. `ARCCHR0006` flags typed command-returning handlers with neither `@onceOnly()` nor an explicit replay handler. Ensure returned commands tolerate a failed partition re-delivering a batch whose earlier commands already succeeded. Spec replay and re-delivery separately: replay must not run a live command, and re-delivery must not repeat the committed effect.

When a reactor genuinely needs scoped application services, opt in with `activateArtifactsInScopes: true` in the Arc-owned client’s `withChronicle` options. Arc DI resolves reactors and reducers in one scope per delivered batch, with the production tenant of the Chronicle namespace (rehearsal namespaces map back to it) and no principal. Explicit registrations win.

For a caller-owned client, pass `chronicleArtifactActivator(() => app.server, eventStore)` as `artifactActivator` and `reactorCommandResultHandler(() => app.server, eventStore)` as `reactorResultHandler` when constructing the client, then set `activateArtifactsInScopes: true` with the client in `withChronicle`. Build Arc before observation starts and dispose Arc before the client.

## Not supported in this SDK

- No direct scope argument or typed dispatch overload: let Arc own the invocation scope and narrow `response` after success.
- No typed business-refusal accessor, missing-handler flag or stable result error code. `isRetryable` is set only when availability could not be decided; retry later. Use structured findings and authorization, diagnose registration/lookup separately and reconcile ambiguous effects rather than retrying by message.
- No public exception-mapper registration or standalone result merger: express known refusals through filters or domain validation; let unknown exceptions take the fault path.
- No leased-occurrence receipt-aware Arc executor: use the owning service's supported receipt-aware workflow when that guarantee is required; ordinary dispatch isn't equivalent.
