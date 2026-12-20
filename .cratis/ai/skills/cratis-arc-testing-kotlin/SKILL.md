---
name: cratis-arc-testing-kotlin
description: Use when writing or diagnosing Kotlin or Java specs that run Arc commands, one-shot queries or observable queries through the real in-process pipeline, including Chronicle appends without a kernel. Not for Spring Boot, HTTP or real-store integration tests, Chronicle-only event or reducer specs (use cratis-specifications-exercise-backend), or for declaring the commands and queries themselves.
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-arc-testing-kotlin/SKILL.md -->

# Specify Arc behavior on the JVM

## Contents

- Choose the harness
- How a scenario runs
- Default path
- Scenario catalog
- Arrange catalog
- Act catalog
- Assertion catalog
- Chronicle appends without a kernel
- Extend scenarios for an integration
- Verify

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

Arc's JVM test support runs the real command, one-shot query and observable-query pipelines in process, using the build's generated artifact module. It exercises pipeline authorization, validation, filters, scopes, response handling, rendering and emission guards, not host request handling. It does not start Spring Boot, HTTP or a Chronicle kernel, and it is not a production host or Screenplay.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## Choose the harness

| Promise under test | Harness |
| --- | --- |
| A command is accepted or rejected, at which stage, with which response or appended events | Command scenario |
| A one-shot query's data, paging, change set, authorization or validation | Query scenario |
| What a live query emits, and when it terminates | Observable query scenario |
| An event append contract or a reducer fold, with no Arc operation involved | Chronicle test support; see `cratis-specifications-exercise-backend` |
| HTTP binding, exception redaction on the wire, required-tenant and tenant-access rejection, Spring wiring | HTTP integration test against the host |
| Persistence, real constraint or concurrency enforcement, projections, reactors | Integration test against the real store |
| A pure function or value rule | Plain unit spec |

Calling a handler or performer directly skips authorization, validation and filters; use a scenario whenever those stages are part of the promise.

## How a scenario runs

- **Selection.** Use the generated module and the exact command type or fully qualified query name (qualified read-model type, dot, query method). Missing commands and one-shot queries fail at construction; a missing observable performer produces an opening failure on collection. Check the selection and regenerate the module if needed.
- **Isolation.** Each scenario has its own registry, derived types and services. Arrange before acting; arrange calls chain. Duplicate service types, policy names, pins and extensions fail during arrangement.
- **Command execution.** The command makes a JSON round trip through Arc's mapper (registered derived types keep their concrete types). Context values are gathered, execution scopes begin, then authorization, validation and custom filters run before the handler and response handling; scopes complete in reverse order. Validate-only runs the same filters without the handler or scopes.
- **Query execution.** Arguments and returned data each make a JSON round trip; the request passes authorization, validation and custom filters before the performer, renderers and read-model interceptors run.
- **Observable execution.** Opening passes authorization, validation and filters, then emissions are collected up to a cap. There is no argument or result-data round trip, so collecting is not a serialization check. Default emission guards rebuild supported arguments per dispatch; an unsupported guarded argument shape terminates unauthorized before any guard runs.
- **Defaults.** Anonymous principal, no tenant, a random correlation id, no application-supplied services, exception-detail context flag on, and round trips on where supported. The validation threshold comes from the operation's metadata: treat-warnings-as-errors makes warnings block; otherwise only errors block.
- **Authorization.** An operation that does not allow anonymous callers requires an authenticated principal, so with the anonymous default it comes back unauthorized before validation or the handler runs. An operation that names a policy the scenario has not registered is also unauthorized.
- **Outcomes.** Pipeline rejections return results. Command and one-shot query round trips run outside the pipeline; serialization failures escape the scenario call instead of returning feedback or a failed result. Setup errors, timeout and caller cancellation also propagate.

## Default path

1. Add the Arc test-support dependency to the test configuration, plus the Chronicle integration when the application appends events. Coordinates are in the language reference.
2. Create a command scenario from the generated module and the exact command type.
3. Register exactly the services the handler and validators request, under the exact type they request. Pin every command-side read model the handler takes, including deliberate absence.
4. Unless the command allows anonymous callers, set an authenticated principal, with the roles, claims or scheme it demands, and register every policy it names. Set a tenant when it is tenant-scoped.
5. Execute, then assert the stage chain: authorized, valid, succeeded; then the response and any appended events.
6. For each promised refusal, execute and assert its specific stage or reason and no append: authorization, business-rule validation, missing read model, constraint or concurrency violation.
7. Name specs by the specs rule (`for_<Subject>/when_<behavior>`), then run the build with warnings as errors.

Use a query or observable scenario only when the promise depends on the query pipeline.

## Scenario catalog

- **Command scenario from a module and command type** — the default for application specs.
- **Command scenario from a manual handler** — framework and extension tests only; contributes no derived-type registrations.
- **Query scenario from a module and fully qualified query name** — the default for one-shot queries.
- **Query scenario from a manual performer** — framework tests only.
- **Observable query scenario from a module and fully qualified query name** — the default when the promise is about live emissions or termination.
- **Observable query scenario from a manual performer** — framework tests only; non-observable transport fails opening, and the performer must return a stream.
- **Selected query name** (query scenarios) — inspect the fully qualified name targeted by the scenario when diagnosing selection.
- **Artifact registry** — register a module, handler or performer and look up the handler for a command type or performer for a query name. Needed only for framework-level lookups; scenarios build their own.

## Arrange catalog

All three scenarios unless marked.

- **Add service** — register one implementation under the exact type requested.
- **Replace services** — install a prebuilt immutable resolver when reusing a service set.
- **Empty resolver** — start with no services or clear an existing scenario's service set.
- **Resolver builder** — collect exact-type registrations and build a snapshot; start empty or copy an existing resolver.
- **Resolver put** — return a new resolver with one registration, leaving the original unchanged.
- **Resolver lookup** — resolve by exact type or inspect membership and size when diagnosing a missing registration.
- **Principal** — identity with name, an authenticated flag, roles, id, claims and an optional authentication scheme; required for every operation that does not allow anonymous callers. The default is anonymous and unauthenticated.
- **Named authorization policy** — register the nonblank name a policy-protected operation references; duplicate names are rejected.
- **Tenant** — tenant id and optional namespace; the namespace defaults to the id.
- **Tenant resolution** — run a tenant resolver against an explicit request context during arrangement and pass its result (possibly absent) downstream as the tenant id; the namespace defaults to the resolved id. Use it to test resolver output and its effect on the operation, not required-tenant rejection or tenant-access checks: exercise those through HTTP. See `cratis-arc-identity-and-tenancy-kotlin` for the resolvers.
- **Correlation id** — a stable id when the spec asserts correlation.
- **Allowed validation severity** — the highest severity that does not block; clearing it restores error-only blocking and overrides the metadata default.
- **Operation validator** — a command validator (command scenario) or query validator (query scenarios); adds rules without replacing the default validation filter.
- **Concept validator** — add reusable rules for a concept wherever the input uses it.
- **Model validator** — add rules on command input or supplied query arguments, not services, omitted defaults or returned data.
- **Concept exclusion** — skip concept rules for one direct public concept member of the owner type, without disabling model rules. See `cratis-arc-validation-kotlin`.
- **Filter** — a command filter or query filter after the built-in authorization and validation filters.
- **Execution scope** (command) — bracket execution with a lifetime concern such as a transaction; it begins before the filters and may amend the final result when it completes.
- **Response value handler** (command) — consume a control value the handler returns and contribute to the result.
- **Context values provider** (command) — contribute named values to each command context before scopes and filters run; a later provider replaces an earlier value of the same name.
- **Read-model pin** (command) — fix the command-side read model of an exact type whatever key the command resolves. No store, query pipeline or kernel is involved; the pin uses the same ownership registry a store would.
- **Keyed read-model pin** (command) — fix it for one command key only; every other key resolves to absence, so the spec also proves the command carries the right key. Scalar keys match concept-wrapped keys.
- **Absence pin** (command) — pin an empty value for a type or key. A required parameter fails validation with the dependency-unavailable reason; a nullable parameter receives null and an optional parameter receives empty.
- **Read-model resolver** (command) — compute command-side state when a fixed pin cannot express it. A resolver claims declared or fallback ownership of its types; pins claim declared ownership, so they win over fallback resolvers, and two declared claims on one type fail. Pin a type once without a key or once per key, never both, and do not also register your own read-model registry service.
- **Renderer** (query scenarios) — shape a performer result before interception; add one when the application renders that result type.
- **Read-model interceptor** (query scenarios) — intercept rendered data; add one when the application applies interception to that model.
- **Emission guard** (observable) — check the rendered, intercepted emission before delivery. Guard errors fail closed by denying and terminating; caller cancellation still propagates.
- **Allow** (guard) — permit delivery if no other guard suppresses or denies.
- **Suppress** (guard) — skip this emission without ending the stream; it does not advance the first-delivery flag or delta baseline.
- **Deny and terminate** (guard) — emit a terminal unauthorized result instead of the payload, then end the stream.
- **Exposed exception details** (command, one-shot query) — sets a pipeline context flag for components that read it; switching it off does not redact scenario results. Assert wire redaction through the host over HTTP.
- **Serialization round trip** (command, one-shot query) — toggle the command input round trip or both one-shot query round trips. Leave on unless deliberately testing without serialization.
- **Argument round trip** (one-shot query) — independently toggle serialization of supplied arguments before the pipeline.
- **Result-data round trip** (one-shot query) — independently toggle serialization of returned data after the pipeline, not of the whole result envelope.
- **Add extension** (command) — apply an integration extension not already registered.
- **Get extension** (command) — retrieve a configured extension by type; an unconfigured type is a setup error.

## Act catalog

- **Execute** (command) — run the full pipeline including handler, scopes and response handling.
- **Validate** (command) — run authorization, validation and filters without the handler or scopes; use it for preflight-only promises.
- **Perform** (one-shot query) — run the query and return one result.
- **Collect** (observable) — open and return the opening failure or the bounded list of collected results.
- **Arguments** (query scenarios) — supply values by parameter name when the query takes input.
- **Paging** (query scenarios) — supply page and page size for a paged request; unpaged by default.
- **Sorting** (query scenarios) — supply field and ascending or descending direction for an ordered request; unsorted by default.
- **Maximum emissions** (observable) — positive cap; a finite stream can complete below it or empty. Reaching the cap stops upstream work.
- **Timeout** (observable) — positive deadline in milliseconds (five seconds by default) for both opening and collection. Timeout and caller cancellation propagate and cancel cooperative upstream work.
- **Full transfer** (observable, default) — deliver the full data payload on each allowed emission without computing a delta.
- **Delta transfer** (observable) — for lists, deliver the first allowed list as a full snapshot, then change sets without the full list, relative to the last delivered list. Non-list data stays full.

## Assertion catalog

Command and query assertions fail with a readable summary of the whole result. Pin the rejecting stage instead of asserting only failure. For a business-rule rejection, assert authorization passed, then match the intended rule reason and member; an invalid result alone does not establish that the rule rejected input.

Command result:

- **Succeed / fail** — overall outcome.
- **Authorized / unauthorized** — authorization verdict, independent of later stages.
- **Valid** — no blocking validation feedback; feedback at or below the allowed severity is dropped from the result.
- **Invalid** — the result is not valid and has at least one feedback entry whose reason is not dependency-unavailable. Validator-failed feedback, including from a thrown validator, satisfies this check. When missing state is the behavior, match the dependency-unavailable reason directly instead.
- **Validation match** — find and return feedback by member (exact), message (case-sensitive fragment) and reason (exact); omitted criteria match anything.
- **Errors / no errors** — whether exception messages were retained.
- **Exception message** — a retained message contains the fragment.
- **Response of type** — assert and return a response assignable to the type.
- **No response** — the command returned nothing.
- **Summary and raw result** — the readable outcome and the underlying command result.

Query result:

- **Ready** — data is ready.
- **Succeed, authorized / unauthorized, valid / invalid** — as for commands except invalid here checks only that the result is not valid.
- **Data equals** — compare the whole payload.
- **Data of type** — assert and return data assignable to the type.
- **Paging** — page, page size and total item count.
- **Change set / no change set** — assert and return the incremental change set, or its absence.
- **Errors / no errors, exception message, validation match, summary, raw result** — as for commands.

Observable result:

- **Succeed** — opening succeeded and every collected emission succeeded. It does not require any emission; add the emission count when one matters.
- **Fail** — opening was rejected; returns the failing result for further checks.
- **Emission count** — exactly this many emissions were collected.
- **Data at index** — the emission at an existing index carries this data; assert the count first. For delta lists, check the snapshot here and inspect later change sets on the raw emissions.
- **Terminate unauthorized** — opening succeeded and the last emission was unauthorized, as after a guard's denial.
- **Raw failure and emissions** — the opening failure, if any, and the collected emissions.

## Chronicle appends without a kernel

With the Chronicle integration on the test classpath, every command scenario discovers its extension automatically. The extension supplies an in-process event log, a default event store, a per-namespace tenant event store resolver, Chronicle's transaction scope and the response handlers that append returned events, as the host does. Do not register those services yourself.

- **Given events** — ordered history for an event source, through the chained or per-source builder. A handler that reads the event log (has events, tail sequence number, events by source and type, events from a sequence number) sees them, and appended events are numbered after them. Givens are excluded from appended events, build no read models, and are recorded in the default namespace, so tenant-namespaced reads do not see them.
- **Constraint violation** — make the next append fail with a constraint id, a message and optional details.
- **Concurrency violation** — make the next append fail for an event source with expected and actual sequence numbers.
- Arranged failures apply in order, one per append; a batch fails as a whole and is not recorded.
- **Appended events** — what the command appended, each with event source id, event and sequence number.
- **Appended count / none** — exact number of appended events.
- **Single appended event of type** — exactly one match, optionally for an event source; returns the event.
- **Constraint violation on the result** — feedback with the constraint-violation reason for a constraint id.
- **Concurrency violation on the result** — feedback with the concurrency-violation reason, optionally for an event source.

Limits: no real constraint or concurrency-scope evaluation, no projections, reducers, reactors or observers. The event store supports only its name, namespace and event log; anything else fails as unsupported. Redaction does nothing. Events must be declared event types. Command-side read models that a projection would produce must be pinned. Prove real enforcement against a running kernel.

## Extend scenarios for an integration

An integration can contribute to every command scenario through a scenario extender registered with the JVM service loader. Extenders are discovered when a scenario is created and applied in class-name order. The extension context exposes the scenario's handler registry and lets the extender add a scope, a response handler, a command-side read-model resolver, an exact-type service or a named policy. Expose the extender's own state so specs can retrieve it from the scenario by type.

## Verify

- Unexpected unauthorized result: check the principal and policy registrations.
- Unexpected invalid result: inspect the reason, particularly if you forgot a pin.
- Assert the exact emission count when it matters; a timeout is not a pass.
- Run the build with warnings as errors and all affected specs. Keep host and real-store checks separate.

For declarations rather than tests, use `cratis-arc-declare-command`, `cratis-arc-expose-query`, `cratis-arc-authorize-request` or `cratis-arc-validation-kotlin`.
