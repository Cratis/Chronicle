---
name: cratis-specifications-isolate-behavior
description: Use when a .NET contributor writes or structures a Cratis Specifications given/when/then spec for behavior invoked directly (a command decision, a validator, a concept, a service with substitutable collaborators), or creates, runs, filters or speeds up a C# spec project, including starting an expensive resource such as a database server or container once per test session and giving each spec an isolated part of it. Not for proofs through the command, query or event pipeline or a scenario harness, or for a command's authorization check or a dependency-wiring check across commands (use cratis-specifications-exercise-backend).
compatibility: Requires a .NET test project. Cratis Specifications is C#-only; other SDKs use their own test runner.
---
<!-- cratis-ai-managed: skills/cratis-specifications-isolate-behavior/SKILL.md -->

# Specify behavior with Cratis Specifications

## Contents

- What a specification is
- When to use it
- How it runs
- Default path
- Structure
- Capability catalog

## What a specification is

Cratis Specifications is the given/when/then layer for .NET spec projects. A specification is one type that describes one behavior: it establishes a context, performs one action, and states each observable outcome as a separately named fact. It plugs into the test framework the project already uses, or runs on its own native runner.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Cratis Specifications is C#-only; for direct logic in other SDKs, use the project's test runner.

Names such as parcel, tariff and dispatcher are illustrative; use the application's own domain language.

## When to use it

- **Direct specification (this skill):** the subject can be invoked without infrastructure, such as an Arc command's decision method, a validator, a concept, a calculation or a service with substitutable collaborators. A failure then points at the rule, not at wiring.
- **Pipeline specification (`cratis-specifications-exercise-backend`):** binding, authorization, validation filters, dependency provision, event appends or read-model projection are part of the promise. A decision that returns an event does not prove the event was appended. Specify each rule at one layer: decision rules here, wiring there.
- **Modelled examples (`cratis-screenplay-specify-outcome`):** the outcome belongs in a Screenplay slice rather than in code.
- **Not at all:** auto-properties, getters, plain forwarding, logging and null checks the type system already enforces. A name starting `when_getting_` usually signals a getter.

## How it runs

- **Lifecycle by name.** A setup phase (given) establishes the context, an action phase (when) performs the single behavior, and a teardown phase releases what setup acquired. Each is optional, takes no parameters, and may be synchronous or awaitable. The given and when phases each accept an alias name; declaring both names for one phase on the same type is a build error.
- **Base first.** All three phases, including the action, discover separate declarations from the outermost base to the concrete specification. An override runs once through the declaring base's slot; a separate declaration adds another call. Keep the action on the concrete specification only, and never call a base phase yourself.
- **One execution, many facts.** By default a class shares one instance: setup and the action run once, every fact asserts against that instance, then teardown runs after the last fact. Some xUnit classes use a fresh instance per fact; see the per-fact lifecycle below. Keep facts read-only because shared facts can run concurrently.
- **Failure propagation.** When setup throws, the action does not run; when either throws, no fact body runs and every fact fails with that exception. Teardown and disposal are still attempted once. In the shared lifecycle a teardown failure is reported as a failure of the class, apart from its completed facts, so a run can fail although every fact passed.
- **Disposal after teardown.** A disposable specification is disposed once after teardown, even when teardown failed.
- **Expected exceptions are outcomes.** The action captures the exception as a value; facts assert on it. Nothing is asserted inside the action.
- **Readable names.** By default a fact is displayed as a sentence built from folder, class and method names. Identities, and therefore filters, keep the code names.

## Default path

1. **Choose the boundary.** Confirm the subject can be called directly; otherwise switch to `cratis-specifications-exercise-backend`. Done when the behavior can be stated as one sentence about one call.
2. **Choose the project.** Reuse the existing spec project and its framework adapter. A new project uses the xUnit adapter; see Choose the package in your language reference. Done when the project builds with exactly one Cratis Specifications adapter or runner package.
3. **Place the file.** Use `for_<Subject>/when_<behavior>`; with several outcomes, make `when_<behavior>/` a folder with one file per condition. Done when the path reads as one sentence and contains only one `when_`.
4. **Arrange the context.** Put shared setup in `given/`, layered from `all_dependencies` (substitutes every collaborator) to `a_<subject>` (builds the subject). Substitute only collaborators the application owns, and prefer a real implementation to configuring a substitute's defaults. Use literal inputs, and inject clocks and random values. Done when the context contains setup only.
5. **Act once.** In the specification, perform exactly one call and keep its result or captured exception in a field. Done when no fact calls the subject.
6. **State facts.** Write one `should_<outcome>` fact per independent outcome, each with one primary assertion against a literal expected value. Identify a refusal by its kind, not its prose, unless the wording is the promise. Await every asynchronous assertion. Done when each fact can fail on its own.
7. **Build and run.** Build with warnings visible and run the affected project's executable; use the existing adapter's test host if the project requires it. See Run and select in your language reference. Done when there are no specification diagnostics, the exit status is zero, every fact passes, and teardown reports no failure.
8. **Prove it can fail.** Break or invert the rule once, watch the intended fact fail, then restore it.

Never wait on the clock. Await the operation that produces the result, under a timeout, because a sleep cannot distinguish a slow system from a broken one. See Wait for a signal in your language reference.

## Structure

- **`for_<Subject>/`:** the unit specified, or `for_<scenario>` when several units take part.
- **`when_<behavior>`:** a single file for one behavior with one outcome set; the only place `when` may appear in the path.
- **`when_<behavior>/and_<condition>`, `with_<state>`, `without_<requirement>`:** one file per condition when the behavior has several outcomes. Add a subfolder only when a condition has several outcomes of its own.
- **`given/`:** folder and namespace for contexts, each named for the state it establishes (`all_dependencies`, `an_open_period`). A context holds setup only: no action, no facts.
- **`should_<outcome>`:** one fact per outcome.
- **One specification per file,** in a public type.

## Capability catalog

Each group names the language-reference sections that give the exact names.

### Writing a specification (see A specification, Lifecycle methods, Given contexts, Capture an expected exception and Skip a fact)

- **Specification base:** the type every specification and context derives from; supplies the lifecycle and the shared instance. Always.
- **Setup phase (given alias):** establishes inputs, substitutes and starting state. One per type in the chain.
- **Action phase (when alias):** performs the behavior once and stores the result. Declare it only on the concrete specification: the runner does not skip inherited actions.
- **Teardown phase:** releases what setup acquired, once after the last fact in the shared lifecycle. Only when setup owns a resource.
- **Asynchronous phases and facts:** await asynchronous work; never fire-and-forget, because unobserved failures are lost. Use completion-only returns; the native runner rejects value-returning awaitables.
- **Reusable context:** a setup-only type in `given/` that specifications inherit. Use it when several specifications share collaborators or a starting state; keep it two or three levels deep at most.
- **Disposal:** a disposable specification is disposed once after teardown; asynchronous disposal wins when both forms exist. Prefer teardown. On TUnit never make a specification disposable, because TUnit disposes it after every fact.
- **Capture any exception:** runs a synchronous action and returns what it threw, or nothing. Use it when the promised outcome is a throw.
- **Capture one exception type:** captures only the named type; any other exception fails the action phase. Use it when a different exception must not pass.
- **Capture from an awaited action:** awaits an asynchronous action and returns what it threw, or nothing. There is no typed asynchronous form; assert the type on the captured value.
- **Skip a fact:** the framework's own skip, with a reason. Use it only for a temporarily inapplicable fact, never to hide a failure.
- **Run cancellation (native runner):** a token signalling that the run was cancelled; running classes still finish their facts, teardown and disposal. Observe it in long-running setup or actions.
- **Per-fact lifecycle opt-out (xUnit adapters only):** request a fresh instance per fact for one class or the whole assembly, only when mutation cannot move out of a fact.
- **Automatic per-fact fallback (xUnit adapters only):** sharing requires plain facts, ordinary framework initialization and one public constructor with no arguments or only framework fixtures. Theories, custom async initialization or non-fixture constructor parameters fall back to the framework lifecycle.

### Assertions (see Assertions)

Assertions read as `should` checks on the actual value and fail with expected and actual. Do not mix in another framework's assertions.

- **Null / not null:** absence or presence of a value.
- **True / false:** boolean outcomes; prefer a specific assertion when one fits, because a boolean failure says only true or false.
- **Equal / not equal:** value equality; the default for single values, including records and concepts. "Not similar" is the same check as not equal.
- **Same / not same instance:** reference identity, when the promise is that the very instance is kept or returned.
- **Matches predicate:** a custom condition on one value, when no specific assertion expresses it.
- **Greater than, at least, less than, at most:** ordering of comparable values.
- **In range / not in range:** inclusive bounds.
- **Exact type:** the runtime type is exactly the type; derived types fail.
- **Assignable type:** the value is an instance of the type or a subtype, given statically or as a runtime type.
- **String contains / does not contain:** a substring, with an optional comparison mode. Only when the text is the specified behavior.
- **Sequence equal:** the same elements in the same order. Use it for an ordered contract.
- **Equal in any order / contain only:** exactly these elements in any order, and duplicates count. Use it for an unordered contract.
- **Contains elements:** each listed element is present; others are allowed.
- **Contains matching / single matching:** at least one, or exactly one, element satisfies a predicate.
- **Does not contain element / matching:** no element equals the value or satisfies the predicate.
- **Each conforms:** every element satisfies a predicate.
- **Empty / not empty / single item:** collection size outcomes.
- **Dictionary has key / lacks key:** key presence in a dictionary.

### Decisions and validators without a pipeline (see Decisions and validators without a pipeline)

These come from the Arc testing package, with routed-event forms in the Arc Chronicle testing package, and work in a plain specification. They do not run authorization, discovery, dependency provision or the pipeline.

- **Returned event, exact type:** exactly one returned value of exactly that type, unwrapping the active branch of a result; refuses tuples and collections. Optional predicate; returns the event for further facts.
- **Returned event, assignable:** the same single-value check, accepting derived types or interfaces.
- **Contains event, exact or assignable:** the first match anywhere in the returned value, including result branches, tuples and collections. It does not check uniqueness.
- **Accepted:** the result holds an accepted value; returns it for chained event assertions.
- **Rejected:** the result holds a rejection of any severity; returns it.
- **Rejected because of a reason kind:** the rejection carries a given reason kind (rule, constraint violation, concurrency violation, validator failed, dependency unavailable, malformed request, framework failure). This is the default way to identify a refusal.
- **Rejected with exact reason:** the rejection message equals the text using an ordinal, case-sensitive comparison. Use it only when the wording is the promise.
- **Routed event target:** an event paired with its event source targets the expected source; returns the pair for payload assertions.
- **Routed collection contains exact event:** finds the exact payload type, optionally restricting the search to a specified source.
- **Routed collection contains assignable event:** finds a derived or implementing payload for a required source.
- **Validator accepts / rejects:** runs a validator directly and expects no failures, or at least one failure whose message equals the text exactly. Warnings count. Conditional rules for commands run.
- **Asynchronous validator accepts / rejects:** awaitable forms with cancellation, required for validators with asynchronous rules. The synchronous forms fail and point to these.
- **Declared operation:** compare a decision's returned operation by value equality. Executing and compensating it are pipeline behavior (`cratis-specifications-exercise-backend`).
- **Authorization, wiring and decision-read checks:** the same packages check, without executing a command, its authorization and dependency wiring against the application's services, and that Chronicle admits its declared decision reads. They prove configuration rather than a decision, so they belong to `cratis-specifications-exercise-backend`.

### Build-time checks (see Analyzers)

Analyzers ship with the library and run by default. Fix the cause; lower one rule's severity only for a deliberate, documented exception.

- **Fact naming:** a fact not named `should_*` (warning).
- **One specification per file:** more than one specification in a file; contexts are exempt (warning).
- **Fact on a context:** a fact declared on a `given` context (warning).
- **Unmarked should method:** a `should_*` method that the framework will not run as a fact (warning).
- **Base phase call:** a derived type calling a base lifecycle phase, which then runs twice (warning).
- **Non-public specification:** a specification with facts that is not public and will not run (warning).
- **Action on a context:** an action phase declared on a `given` context (warning).
- **Fact mutates context:** a fact assigning, adding to, disposing or reconfiguring shared state (error).
- **Ambiguous alias:** both names for one phase on one type (error).
- **Fire-and-forget method (native runner):** a fact or phase that cannot be awaited and loses its failures (error).
- **Reflection fallback (native runner):** an inaccessible method on a generic base type that is not trim- or AOT-safe; make it accessible (warning).
- **Fact calls a state-changing member:** a fact that probably changes the context, such as executing a command or dequeuing (warning).
- **Experimental API:** use of shared resources must be acknowledged explicitly.
- **Analyzer switch:** on by default, off, or editor-only; never remove the analyzers by excluding package assets.

### Project, runner and run options (see `references/csharp-running.md`)

- **Framework adapter:** exactly one package for xUnit (the default for a new project), NUnit or TUnit; xUnit and NUnit have a separate package per major. Match the runner and major the project already uses. xUnit generates its framework registration; remove a hand-written duplicate.
- **Native runner:** no third-party framework, with compile-time discovery, facts found by name, parallel classes and concurrent facts. Choose it for a new suite that needs fast startup or documentation reports. It does not support parameterized cases, framework fixtures, traits or categories, or a per-fact lifecycle.
- **Select by tree path (native):** the assembly, namespace, class and fact code names, with wildcards.
- **Select by identifier (native):** one class or fact by its stable identifier; unsupported filter types fail instead of running everything.
- **Parallel classes (native):** caps concurrently running classes, from an option or environment variable; one runs them one by one.
- **Sequential facts (native):** runs a class's facts one at a time.
- **Fail fast (native):** stops starting classes after the first failure.
- **Last failed first (native):** starts previously failing classes first.
- **Shard (native):** runs one shard of the classes, for splitting across CI jobs.
- **Run cache (native):** stores durations and failures to order runs; can be relocated or disabled.
- **Console detail (native):** quiet, normal or detailed with durations, phases and stack traces; colour can be turned off, also by the standard no-colour variable.
- **Reports (native):** a Markdown file, a JSON file or the CI step summary, written after the run; repeatable. Also the standard TRX report.
- **Framework filters (adapters):** select by fully qualified name through the project's executable or test host using its own filter syntax. Readable names do not change what filters match.
- **Readable names switch:** on by default; turn it off only for tooling that needs the original display names.
- **Shared lifecycle switch (xUnit adapters):** returns the whole project to per-fact instances. Other runners always share.
- **Phase timings:** records each setup, action and teardown duration, flags phases over a slow threshold, and optionally writes JSON. Enable it per project, for one run through the environment, or with the native runner's timing options when a suite is slow and the cause is unknown. Fix the slow setup instead of raising the threshold.
- **Runtime tuning:** non-concurrent garbage collection and no dynamic profile-guided optimization for short runs; explicit SDK settings win. Use it only with a measured gain.
- **NUnit fixture parallelism:** opt-in parallel fixtures; do not combine it with an assembly-level parallelization attribute.
- **Generated hooks (adapters):** a registration that reports failed assertions as the framework's own failures (xUnit, NUnit) and a session-end hook that stops shared resources and writes the timings file (NUnit, TUnit). Each can be switched off; leave both in.
- **Shared resource (experimental):** one expensive resource, such as a database server, started lazily once per session and stopped at its end, last started first. Get it when many specifications need it.
- **Leased part (experimental):** an isolated part of a shared resource for one specification, released after teardown with the most recent lease first. It requires the shared-resources switch.
- **Borrowed resource (experimental):** shares a resource that something else owns, starts and stops.
- **Resource factory (experimental):** creates the resource on first use when it has no parameterless constructor.
- **Lease context (experimental):** gives the leasing specification's type, display name and a session-unique lease identifier for naming isolated parts.
- **Resource limits (experimental):** caps concurrent leases per key group (exclusive or unlimited are possible), lets resources share a key, and sets a stop timeout. Several limited groups must be leased in ordinal key order, once each; out-of-order leasing fails instead of risking a deadlock.

The `specs` and `specs.csharp` rules hold the always-on constraints when they are installed.
