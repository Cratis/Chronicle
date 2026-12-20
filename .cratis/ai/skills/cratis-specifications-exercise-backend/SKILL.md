---
name: cratis-specifications-exercise-backend
description: Use when a spec must prove an Arc command or query pipeline outcome, Chronicle appends or refusals, projection or reducer state, reactor or occurrence effects, a running kernel guarantee, or an assembly-wide check that every command's handler and validator dependencies are registered without executing any command. Not for Arc Node.js or JVM in-process pipeline setup, direct decisions without a pipeline, or UI specs. For Node.js and the JVM, use this skill for Chronicle-specific proofs and real-store integration.
compatibility: Requires the test runner the application already uses and the Arc or Chronicle testing package released for its SDK.
---
<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/SKILL.md -->

# Test the backend promise at its owner

## Contents

- How the harnesses work
- Choose the harness
- Default path: a command scenario
- Write the spec
- Capability catalog
- Read your SDK reference

## How the harnesses work

Cratis testing kits run the production code path in process and substitute only what a spec should not depend on. A **command scenario** sends one command through the real Arc pipeline: authorization, validation, value generation, dependency provision, the handler and commit. With Chronicle attached, the handler's appends go to an in-process event log that the scenario records, so a spec can assert which events this command appended, separately from the history it seeded. A **query scenario** performs a query, or observes an observable query, through the same pipeline and returns the result or its emissions.

Chronicle scenarios exercise one artifact against an in-process event log: an **event scenario** for append contracts, a **read-model scenario** that folds given events through the real projection or reducer definition, a **reactor scenario** that delivers events to a reactor and records what it produced instead of executing it, and, where the SDK has one, an **occurrence scenario** that drives a trigger handler with an explicit clock. Nothing runs in the background: delivery happens when the spec asks, and time moves only when the spec advances it.

The substitute is not a kernel. Every SDK states which layers it stands in for (for example constraint shapes, concurrency scopes, projection features, observer retry, durable storage). When the promise lives in a substituted layer, prove it against a running kernel, and when it lives in transport, through an HTTP host. An in-process append proves what the command wrote to the scenario log, not that a kernel would accept it.

A scenario reports three different things; keep them apart:

- **An outcome** (accepted, refused, not authorized, a constraint violation) comes back as a result. Assert it.
- **A setup error** is raised when the arrangement is wrong: a command, query or artifact the scenario does not know, a caller, clock or pinned value configured after the first execution, seeded history the log refuses, or a scenario used after disposal. Which of these an SDK raises varies. It is a fault in the spec, never a result to assert. Fix the arrangement; your language reference names each error and its fix.
- **An unsupported operation** is raised, where the SDK has one, when the spec reaches a layer the substitute does not model. Move that proof to a running kernel instead of working around it.

## Choose the harness

Pick by the guarantee the spec has to prove, not by the artifact's name:

| Harness | Proves | Does not prove |
| --- | --- | --- |
| Direct call | The decision a handler or validator makes from its inputs | Binding, authorization, filters, commit |
| Command scenario (default) | The pipeline outcome of one command: authorization, validation, provided dependencies, the decision, the events it appended and the response | That a kernel accepts or persists the append; transport binding |
| Slice | The same for an event-sourced command, phrased as given events, run, then events or refusal | Anything a command scenario does not |
| Query scenario | Argument conversion, validation, authorization and the returned or pushed result | Transport, authentication schemes, a live subscription |
| Event scenario | What the event log accepts: constraints, concurrency scopes, resulting sequence numbers | Storage durability, multi-process races |
| Read-model scenario | The instance a projection or reducer produces from given events, by key | Registration, catch-up, replay or delivery in a running store |
| Reactor scenario | The events or commands a reactor produces for delivered events, and its batch outcomes | Subscription, retry scheduling, discovery |
| Occurrence scenario | A trigger handler's receipts, retries, lease expiry and quarantine, with explicit time | Restart, clustering, storage durability |
| Graph scenario | The nodes and edges graph projections build from events | A real graph database |
| Authorization check | Whether a given caller satisfies a command's authorization declaration | That the pipeline enforces it; scheme-bound authentication |
| Wiring check | Every command's handler and validator dependencies resolve | Any command's behavior |
| Running kernel | Discovery, persistence, observer delivery, server-side projections, real constraint and concurrency enforcement | Nothing faster harnesses already prove; keep these few |
| HTTP host | Routing, JSON binding and transport of a command or query | Rules already proven below it |

If the decision can be invoked without the pipeline, call it directly in the project’s spec runner. See Decision and validator checks without the pipeline and the support boundaries in your language reference.

Commit one spec per uncovered consequential rule, and add the accepted case only when the handler decides something. See the case defaults under **Verify** in the `general` rule and use the `specs` rule to distinguish contract coverage from proposed cases; both rules are installed with every Cratis profile. Do not repeat a decision a direct spec already covers.

## Default path: a command scenario

For a command, this is the path unless the catalog below says otherwise:

1. Select the command harness for the command type as shown in your SDK reference. For an event-writing command, use its Chronicle-capable setup and register the required artifacts.
2. Arrange only what the rule depends on. Seed history when the rule needs log history or the harness can fold it into injected models; otherwise pin the required model or use the setup in your SDK reference. Set the caller when authorization matters.
3. Execute the command once and keep the result.
4. Assert the outcome on the result (successful, refused for a specific reason, not authorized), then the events this execution appended: type, event source and values. For a refusal before commit, also assert that nothing was appended.
5. Dispose the scenario after the spec.

Names in examples across this skill's references are illustrative.

## Write the spec

1. Seed only the history or state the rule depends on, before the action. Seed an unrelated record as well when the spec must tell earlier history from this command's work.
2. Act once.
3. On refusal, assert the specific reason: stable rule metadata and member, the constraint name, or authorization denial. A bare "not successful" also passes when the caller was unauthorized or a required read model was missing, so the rule under test may never have run.
4. For an accepted event-writing command, assert the event, source and values. For a response-only command or query, assert the promised response fields or rows instead.
5. Await every assertion that returns a task, future or promise; otherwise the runner can finish before a failing assertion completes.
6. For delivery against a running kernel, wait on a bounded completion signal for the observer or append under test, not a sleep or polling loop. Without that signal, an append does not prove delivery.
7. Before combining two scenarios, seeding one fact in two places, or handing a scenario's read surface to the code under test, read what each scenario does not prove and which members it has in your language reference. A member another scenario has is not implied, and a hand-built substitute for the read surface proves no fold.

For a decision or validation rule, the spec should fail if the rule is removed and pass when it is restored. For delivery, require the exact promised observation after the completion signal.

## Capability catalog

Exact names, signatures and per-SDK gaps are in your language reference under matching headings. "Where supported" means some SDKs lack it; the reference says what to do instead.

### Command scenario

- **Create for a command type**: the entry point; one scenario per spec class or test.
- **Register services**: replace or add a dependency the handler or validator needs, before the first execution.
- **Execute**: run the full pipeline once and return the command result.
- **Validate**: run authorization and validation only, without handling or committing; use when the promise is "this input is refused".
- **Set the caller**: a principal or claims, or unauthenticated; use for authorization rules.
- **Set the tenant**: execute under a specific tenant without changing the caller's.
- **Fix the clock**: pin the scenario's wall clock so time-derived values are deterministic.
- **Pin a generated value**: fix a server-generated parameter (an id, a timestamp) for this or a nested command; where supported, read back generated values captured across executions, or allow unpinned values to generate normally.
- **Pin a read model**: give the command a read-model instance for a key instead of folding events.
- **Serialization round trip**: where supported, send the command and response through the wire shape to catch values that do not survive serialization.
- **Correlation id, allowed validation severity, exposed exception details**: where supported, when the spec depends on them.

### Command result assertions

- **Successful / not successful**: the overall outcome; prefer a specific refusal assertion.
- **Valid / has validation errors**: whether validation refused it.
- **Validation error for a member or message**: locate feedback; prefer stable rule metadata to message prose.
- **Validation error because of a reason**: a machine-readable refusal reason.
- **Rejected with an exact reason**: where supported, the exact rejection message.
- **Constraint violation for a named constraint**: the event log refused the append because of that constraint.
- **Concurrency violation**: where supported, the append conflicted with a concurrent writer.
- **Authorized / not authorized / denied**: the authorization outcome.
- **Has / has no exceptions**: an unexpected failure, or its absence.
- **Has a response / no response**: the command's returned value.
- **Operation executed / compensated / no operation invoked**: where supported, observed command operations and their compensation.

### Appended events

- **Appended event of a type**: for an event source, optionally with a predicate or validator on its values.
- **Appended events in order / in any order**: exact types and values from this execution only.
- **Appended no events**: overall or for one event source; pair with pre-commit refusals, not failures reported after commit.
- **Tail sequence number**: where supported, the log's position after the command.
- **Completed stream**: where supported, the command closed a stream or event-source scope.
- **Appended events list**: the raw record when a bespoke assertion is clearer.

### Seeding before the act

- **Events for an event source**: arrange prior log history; use it for constraints, stream routes or injected read models only where the harness supports them.
- **Read model for an event source or key**: a pinned instance, or deliberately no instance, when its construction is not under test.
- **Decision reads**: where supported, the command's guarded reads (uniqueness, read protection) run against one real in-process log; the scenario selects this from the command's declarations.
- **Simulated store refusal**: where supported, make the next append fail with a constraint or concurrency violation to test how the command reports it.
- **Competing appends**: where supported, append between the handler's read and its commit. This verifies framework concurrency handling; use it only for an explicit need.

### Slice

Where supported: one event-sourced command as given events, optional given caller and read models, run, then assert success, rejection, denial, appended events in order or any order, or none.

### Decision and validator checks without the pipeline

Where supported: assert a handler's returned decision is or contains an event of a type, or that a decision result was accepted or rejected for a reason; assert a validator accepts or rejects a command. For direct decisions use the project’s own spec runner; see your language reference.

### Authorization check and wiring check

Where supported: check whether a caller is authorized, denied or unsupported for a command type without executing it; check that every command in a set of assemblies or types can be resolved and executed, or list the wiring problems. An application-specific dependency resolver that the check cannot see needs a custom wiring rule, where supported.

### Query scenario

- **Create for a query**: by read model and query name or method.
- **Perform**: return the query result, with arguments and, where supported, paging and sorting.
- **Observe or collect**: for an observable query, the initial result and subsequent emissions, bounded by a count or timeout.
- **Seed**: events projected into the read model on demand, or a pinned read-model instance.
- **Caller, context, serialization round trip**: as for commands; tenant where supported.
- **Result assertions**: successful, has data, paging, change set, ready, validation errors, authorized or not; for observables, emission count, termination or rejection.

### Event scenario

- **Given events for an event source**: prior history.
- **Single act append**: submit one event and inspect its result.
- **Atomic act batch**: where supported, submit events together to prove all-or-nothing acceptance.
- **Committed history and append outcomes**: distinguish what reached the log from refused writes and setup history.
- **Append result assertions**: successful or failed, constraint violation (by name), concurrency violations, errors, or their absence.
- **Event log assertions**: appended event of a type at a sequence number or for a source, tail sequence number.
- **Constraint and concurrency fidelity**: which constraint shapes and concurrency scopes the in-process log enforces varies by SDK; check your reference before relying on it.
- **Closed scopes and redaction**: closing and reopening a scope and redacting events run in process where the SDK supports it (C#: "Close and reopen a scope" and "Redact events" in the events reference). Revising an event, and how projections and reactors react to a redaction, need a running kernel.

### Read-model scenario

- **Create for a read model**: discovers its projection or reducer; where supported, define a projection for this scenario only.
- **Given events for an event source or key**: optionally on a stream route or with tags.
- **Seed a read model instance**: a starting state for a key.
- **Instance / instance for a key / all instances**: the folded result.
- **Exactly match, partially match, no read model**: where supported, assert the folded result.
- **Strict event subscription and strict fidelity**: where supported, refuse events the projection does not subscribe to, or refuse results from substituted layers.
- **Observe other scenarios**: where supported, fold committed history from an event or reactor scenario instead of manually duplicating it.

### Reactor scenario

- **Create for a reactor**: real handler methods, recorded side effects.
- **Given events for an event source**: delivers them; where supported, a page of events across sources as one batch, recorded history without delivery, and seeded or absent read models the reactor takes.
- **When events for an event source or page**: deliver the act in order; use a page for a batch that spans multiple partitions.
- **Route filters**: where supported, the scenario applies the reactor's source and stream-type filters to givens, so seed givens on the route the reactor filters on. Prove any filter the scenario does not apply (C#: "Route filters in the scenario" in the reactors reference) against a running kernel.
- **Activation and store substitutes**: where supported, supply dependencies the reactor needs for delivery.
- **Result hook**: where supported, claim a returned effect instead of using the default recorder.
- **Produced**: inspect recorded return values and their destinations; supported effect types vary by harness.
- **Delivery results**: where supported, inspect handled events, skips and errors separately from recorded effects.
- **Should have produced / not produced**: an effect of a type, optionally matching a predicate or event source; in order or any order where supported.
- **Batch partition outcomes**: where supported, that a partition failed or was deferred.
- **Redeliver**: where supported, deliver a recorded occurrence again to prove the reactor is idempotent.

### Occurrence scenario

Where supported: record a trigger with an idempotency id, deliver the next occurrence (normally, with an injected failure, or without completing), read an occurrence's status, assert a receipt, quarantine or appended event, advance the scenario clock, and drop replies after commit to simulate an unknown outcome.

### Graph scenario and graph substitutes

Where supported: append events and read the nodes and edges graph projections built, or seed nodes and edges directly; substitute the graph or graph session to answer queries with set-up rows and read back what was asked.

### Running kernel and HTTP host

- **Isolated store per test**: a unique event store or namespace so specs run concurrently.
- **Fixtures**: where supported, a fixture that starts the kernel (in or out of process) and the application host.
- **Observer readiness**: wait for the observer to be active before the act when the host exposes readiness.
- **Append completion**: where supported, wait for affected observers after the append, require successful completion, then read the keyed result.
- **Observable query pushes**: subscribe through the host for transport and real-store proofs; await the initial and distinguishing emissions separately.
- **Event log assertions**: appended event, next and tail sequence number against the real store.
- **HTTP**: execute a command or query through the hosted endpoint for transport and binding.
- **Fixture configuration**: where supported, replace host services such as an external dependency, list the artifacts a context registers instead of discovering them, and keep a spec-only artifact out of discovery.
- **Stored state**: where supported, read the persisted event store or read-model database directly, and revise or redact stored events to prove how the application reacts.
- **Fixture failures**: a kernel that stopped or a host that could not start fails every later spec the same way. It is an environment fault: fix the cause and rerun; do not retry the spec.
- **Keep them few and separate**: put these specs in their own project so unit and filtered runs never start infrastructure. Start the expensive host once per fixture, isolate state per spec, and bound every wait and every cleanup with a timeout. For a database server or container that no Chronicle fixture provides, C# specs start it once per session and lease an isolated part per spec with Cratis Specifications shared resources; see `cratis-specifications-isolate-behavior` (where installed).

## Read your SDK reference

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

- `references/csharp-colocated.md`: read when a C# application project compiles its specs beside its slices instead of in a separate spec project (project setup, Release exclusion, how to run them).

Read [provenance](references/provenance.md) when checking attribution.
