---
name: cratis-arc-invoke-command
description: Use when a backend service, job, import or server-rendered screen must execute an existing Arc command in process, preflight it or interpret its result, including a screen binding that also reads snapshot and live queries in process. Also use when adding behavior every command passes through, such as context values providers, filters (for a filter that denies access use cratis-arc-authorize-request), execution scopes or runners, exception mappers and response value handlers. Not for declaring the command, implementing a validator or binding a browser action through a generated client.
compatibility: Requires an Arc backend with the command already declared.
---
<!-- cratis-ai-managed: skills/cratis-arc-invoke-command/SKILL.md -->

# Invoke an existing Arc command

The command pipeline is the application entry point for a write. Calling the handler directly bypasses the checks that decide whether it may run and the machinery that processes what it returns. A command need not append events or return a payload to succeed. A server-rendered screen that executes commands in process, instead of through a generated client, uses the same pipeline; the language reference covers the binding where the SDK ships one.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Default path

1. Obtain the configured pipeline from the owning host. Use the registered command and the operation's trusted principal, authorized tenant and correlation context. A new service scope creates neither an identity nor a tenant grant.
2. Execute the command instance once through the pipeline and wait for completion. Let the pipeline manage its scope. On refusal, do not call the handler as a fallback.
3. Check for a call-level error, then check the result's success verdict. Only on success consume the optional response and record completion. An empty response is not failure; a completed call is not necessarily success.
4. Exercise an accepted and a refused command through the pipeline; verify the caller does not report a rejected item as done. For batches decide whether to stop or continue per item; independent invocations are not an atomic batch.

## Invocation capabilities

- **Execute an instance:** use for trusted in-process dispatch without HTTP body binding.
- **Bind then execute:** use the host's named or wire-input entry point when the input has not yet been bound to the command type.
- **Validate only:** authorize and check without running the handler. Use for early feedback, not as a permission grant, reservation or guarantee that execution will commit.
- **Request a typed response:** select the declared client payload, not an event, operation or multi-value wrapper; distinguish absence from a valid zero value.
- **Reuse scoped services:** pass a caller-owned scope only when the command must use those dependencies. Do not pass a root provider; the caller retains disposal responsibility.
- **Select tenant and principal:** establish trusted context before creating scoped dependencies in off-request work. Do not promote a command field to proof of membership.
- **Allow a validation severity:** set the caller's permitted severity only when the workflow accepts those findings, subject to the command's blocking policy. See `cratis-arc-validate-command`.
- **Cancel or bound a call:** propagate the operation's cancellation signal or deadline; inspect both the call and result error paths. Cancellation is not proof that an external write did not happen.
- **Cross a service boundary:** POST the command's declared JSON body to its published execution route. Use its validation route only for preflight. Check transport status and the returned envelope; never infer a missing response means the write failed.

## Result capabilities

- **Success:** requires authorization, no remaining validation findings and no exception messages. Use this verdict rather than validity alone.
- **Denial:** inspect authorization and any safe refusal reason. Do not retry unchanged credentials to resolve a confirmed denial.
- **Invalid input or rejected rule:** inspect structured findings, members and reason rather than matching rendered text. A constraint conflict needs a different decision; stale state needs reloading before deciding again.
- **Classified business refusal:** where available, request the typed refusal; an unclassified failure is not necessarily a business rejection.
- **Temporary refusal:** use an explicit retryable indication to distinguish temporary unavailability from a permanent denial. Do not blindly repeat an ambiguous external effect.
- **Missing handler:** treat an explicitly missing registration as a deployment fault, not invalid user input.
- **Execution fault:** retain the correlation identifier and any stable error code for diagnostics; do not expose exception messages or stack traces indiscriminately.
- **HTTP status:** use the host mapping (normally 200 success, 400 invalid, 403 denied, 500 fault; 503 for an explicitly retryable refusal where supported). Authentication and transport failures can precede any command result.
- **Completion and recovery observations:** use server-side evidence for operations and persistence, not as a public response contract or a substitute for the success verdict.

## Conditional pipeline mechanisms

In C#, `references/csharp-extensions.md` covers context values, filters, execution scopes and their lifecycle, response value handlers and result construction; `references/csharp.md` covers exception mapping and occurrence effects.

- **Context values provider:** supply trusted per-invocation facts needed across commands, rather than adding caller-editable fields.
- **Authorization filter:** apply a cross-cutting access decision before ordinary checks; use `cratis-arc-authorize-request` for identity and policy design.
- **Availability or ordinary filter:** stop execution for a shared availability or validation rule, not to disguise a permission denial as invalid input.
- **Execution scope or runner:** wrap command execution when an integration needs ambient per-command state or must own completion, rollback or release of invocation resources. Which stages each wraps (validators, preparation, handling) differs by SDK; the language reference says. A service lifetime is not a transaction.
- **Response value handler:** consume a returned server-side effect in the pipeline; leave only the intended payload for the caller.
- **Exception mapping:** translate only known integration refusals into failed results with the original correlation; leave unknown exceptions on the fault path.
- **Result construction and merging:** when implementing a pipeline extension, use the SDK's result constructors and combination rules to preserve failures, not overwrite them with success.
- **Nested Chronicle dispatch:** use the active execution when a child's events must commit with its parent's. Await the child and propagate refusal; child success is not proof of a durable append.
- **Occurrence effect (C# only):** dispatch a leased occurrence's command through the receipt-aware executor with a stable name per effect, not a fresh independent pipeline call.
- **Reactor follow-up:** use the integration's command-returning reactor contract instead of issuing an untracked write; see `cratis-chronicle-react-to-fact` for replay and redelivery.
