<!-- cratis-ai-managed: skills/cratis-arc-invoke-command/references/kotlin.md -->
# Invoke a command from Kotlin

Use the owning host's `io.cratis.arc.commands.CommandPipeline` in a suspending service. The command's generated handler must be in the host's `CommandHandlerRegistry`. Spring Boot auto-configuration supplies a pipeline bean with the registered filters, scopes, context providers and response handlers. Inject that bean; constructing a bare pipeline for a job would bypass those integrations. Names below are illustrative.

## Execute or preflight

```kotlin
// Inside a suspending operation; all context arguments come from the trusted host.
val options = CommandExecutionOptions(
    correlationId, principal, scopedResolver,
    tenantId = authorizedTenant, tenantNamespace = namespace
)
val result = pipeline.execute(ReleaseParcel(parcelId), options)
when {
    result.isSuccess -> markReleased(parcelId, result.response)
    !result.isAuthorized -> recordDenial(result.correlationId, result.authorizationFailureReason)
    !result.isValid -> showFindings(result.validationResults)
    else -> recordFault(result.correlationId)
}
```

`CommandExecutionOptions` takes a UUID, `ArcPrincipal` and execution-scoped `ServiceResolver`. Reuse the caller's resolver only within its lifetime. Tenant fields default to null; keep identity and tenancy out of caller-editable input. `exposeExceptionDetails` defaults to false; core still retains `exceptionMessages` and `exceptionStackTrace` for protected diagnostics. `hasExceptions` tests for messages. `isSuccess` requires authorization, validity (no remaining findings) and no messages. The nullable `response` on `CommandResult<*>` is absent on failure and optional on success. If a response is declared, check its expected runtime type rather than treating null or zero as rejection.

- **Preflight:** `pipeline.validate(command, options)` resolves the handler and runs filters, not execution scopes, the handler or response consumers. Execute separately when ready; state and permissions can change.
- **Severity:** absent `allowedValidationSeverity`, only `Error` findings remain blocking. For a workflow that must also block warnings, set `allowedValidationSeverity = ValidationResultSeverity.Information` when constructing options. Only severities above an explicit threshold remain (`Unknown`, `Information`, `Warning`, `Error` in increasing order). Do not forward an unchecked caller threshold.
- **Findings:** inspect each finding's `members`, `reason`, `reasonDetail`, `severity`, `message` and optional `state`. Chronicle `constraintViolation` calls for a different decision; for `concurrencyViolation` reload before deciding again.
- **Cancellation:** call from the owning coroutine; e.g. `withTimeout(2_000) { pipeline.execute(command, options) }`. Let cancellation propagate rather than converting it to a refusal. A timeout does not prove an external effect was undone.
- **HTTP:** POST the declared JSON to the published command route, or POST the same body to its `/validate` suffix for preflight. Spring accepts `X-Allowed-Severity` subject to host policy. Inspect both the HTTP exchange and result. `ArcHttpStatusMapper.map(result)` selects 200 for success, then 403 for denial, 400 for findings, 503 when `isRetryable` (`CommandResult.retryable(correlationId, message)`), otherwise 500. Authentication can fail before this mapping.

## Result helpers

Extensions in `io.cratis.arc.results` shorten the branching above. They exist for both `CommandResult` and `QueryResult` and are Kotlin-only.

| Helper | Behaviour |
| --- | --- |
| `result.fold(onSuccess = { response -> … }, onFailure = { failed -> … })` | Picks one branch by `isSuccess` and returns its value; the failure branch gets the whole result. |
| `result.onSuccess { response -> … }` | Runs the block only on success and returns the same result for chaining. |
| `result.getOrThrow()` | Returns the nullable response (or query data); throws `IllegalStateException` carrying the denial reason, validation messages or exception messages when the result did not succeed. Use it only where a failure is a programming error, such as a seeding job. |
| `result.validationOrNull()` | The findings, or null when there are none. |

## Compose the host pipeline

For a custom host use `DefaultCommandPipeline(handlers, commandFilters = filters, executionScopes = scopes, responseValueHandlers = consumers, contextValuesProviders = providers)`. All four extension collections default to empty; built-in response handlers remain installed. In Spring expose the extensions as ordered beans instead.

- **Trusted facts:** `CommandContextValuesProvider { mapOf("depot" to assignedDepot) }` contributes to `context.values` before scopes and filters. Source facts from trusted host state.
- **Authorization:** implement `AuthorizationCommandFilter.execute(context)` returning `CommandResult.unauthorized(context.correlationId, safeReason)` or `CommandResult.success(context.correlationId)`. Authorization filters run first. The filter loop stops on its first unsuccessful merged result, before applying severity filtering.
- **Ordinary rule:** `CommandFilter { ctx -> if (receivingOpen()) CommandResult.success(ctx.correlationId) else CommandResult.invalid(ctx.correlationId, listOf(ValidationResult.error("Receiving closed"))) }`. This is invalidity, not denial or a retry signal.
- **Execution boundary:** implement `CommandExecutionScope.begin(context)` to open per-execution resources before filters. In `complete(context, result)` commit only on success, otherwise roll back; return null to leave the result unchanged or a result fragment to amend it. Begun scopes complete in reverse order. `executionScopeCompletionTimeout` on `DefaultCommandPipeline` is a positive cooperative timeout per best-effort completion (default five seconds), not a command deadline.
- **Returned effects:** implement `CommandResponseValueHandler.canHandle(context, value)` narrowly (e.g. `value is DepotAudit`) and `handle(context, value)` to process the effect and return `CommandResult.success(context.correlationId)` or a failure. Leave only the declared client payload unconsumed.
- **Result fragments:** use `CommandResult.success(id)` or `success(id, payload)`, `unauthorized(id, reason)`, `invalid(id, findings)`, `malformed(id)` for bad input, `missingHandler(id, name)` for absent registration, or `error(id, safeMessage)`. `exception(id, throwable)` captures diagnostics; `fromException(id, throwable)` converts a well-formed, nonempty `ValidationFailure` into findings, otherwise retains exception details, and propagates cancellation. Preserve the active ID. Merge is internal: the pipeline combines authorization by AND, concatenates findings and errors, and suppresses failed responses.

## Nested Chronicle work

In a live parent execution use `val child = pipeline.execute(childCommand, CommandExecutionOptions.nested(parentContext))`. This preserves the parent's trusted options and joins its root; the pipeline also recognizes an inherited execution in coroutine context. Await the child and propagate refusal. With Chronicle enlisted, child success stages work; it does not certify a durable append. Test that both histories advance on outer success and neither advances on child or outer refusal. A failed joined execution marks the root rollback-only; never launch a detached child with a saved context.

## Reactor follow-up

In a Chronicle reactor, hand follow-up commands to the injected `ChronicleCommandSideEffectHandler` (`io.cratis.arc.chronicle`; a bean under Spring Boot auto-configuration) instead of calling the pipeline with a made-up identity: `val result = sideEffects.execute(ReleaseParcel(parcelId), this::class.java, eventContext)`. `canHandle(value)` tells whether a value qualifies. The value must be one registered command or a non-empty aggregate (collection, array, tuple or multi-value response) whose leaves are all registered commands; anything else returns an error result. Commands run sequentially and the first failed result is returned, ending the run. Each is an independent top-level execution, so earlier commands stay durable when a later one fails. Correlation comes from the event context, and its namespace is used as the tenant. The principal is the event's causing identity with no roles, unless the reactor class carries `@ExecuteCommandsAsSystem("dispatcher")`, which runs them as the system identity with exactly those roles (blank roles are rejected). Inspect the returned result and fail the reaction on refusal rather than acknowledging the event; replay and redelivery rules are in `cratis-chronicle-react-to-fact`.

## Not supported in this SDK

- No in-process name/JSON dispatch or generic payload-selecting execute overload: bind through the HTTP host or pass a registered instance, then inspect the successful response.
- No typed business-refusal accessor, stable result error code or missing-handler flag: use structured findings where available, use correlation for diagnostics, verify registrations at deployment and never classify by matching exception text.
- No public result merge or pluggable pipeline exception mapper: return fragments or translate known failures at the integration boundary; leave unexpected faults visible to host diagnostics.
- No recovery or operation-outcome collection on the result: verify effects through the owning store after root completion.
- No receipt-aware occurrence command executor: a reactor follow-up is the only tracked delivery route; do not present an ordinary pipeline call as once-per-occurrence.
