---
name: cratis-specifications-test-typescript-behavior
description: Use when writing or repairing an isolated TypeScript spec for a calculation, parser, serializer, view model, or command decision invoked directly in the package's runner, or the client-side validation of a generated command proxy without a backend. Not for the Arc Node command or query pipeline (use cratis-arc-testing-typescript), mounted UI (use cratis-specifications-test-application-ui), or C# specs (use cratis-specifications-isolate-behavior).
---
<!-- cratis-ai-managed: skills/cratis-specifications-test-typescript-behavior/SKILL.md -->

# Specify isolated behavior in the package's runner

## Contents

- What an isolated spec is
- Choose the boundary
- What each spec proves
- How a given context behaves
- Default path
- Capability catalog
- When a result cannot be trusted

## What an isolated spec is

An isolated spec arranges inputs and owned collaborators, calls one behavior directly, and observes its result or effect without starting the application. Use the package's test project and match the adjacent specs. Keep one behavior per file and one read-only observation per test. Follow the `specs` rule for naming and the language reference for runner setup.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## Choose the boundary

| Promise to prove | Where |
| --- | --- |
| A calculation, parser, serializer, mapping or value rule | This skill: call the function directly |
| A view model's decisions without mounting the UI | This skill |
| The calculation or branch inside a command handler, given explicit inputs | This skill: call the handler on a command instance |
| What a generated command proxy rejects locally, with no backend | This skill: `validateClientSide()`; see the SDK reference |
| Validation, authorization, preparation, service binding, or result envelope in the Arc server pipeline | `cratis-arc-testing-typescript` |
| Which events a command appends, or which read model a projection produces | `cratis-specifications-exercise-backend` |
| A mounted screen that responds to input, navigates or survives a refusal | `cratis-specifications-test-application-ui` |

A direct call bypasses Arc's pipeline. Cover the decision's branches directly and prove the wiring at the pipeline layer, not the same rule at both layers. Skip getters, forwarding, and other trivial code with no consequential behavior of its own.

## What each spec proves

Default: call the behavior directly with explicit inputs. Reach for the other rows only when the promise is the one named in their first column.

| Spec | Proves | Does not prove |
| --- | --- | --- |
| Direct call of a function, view model or handler | The decision for those inputs | Validation, authorization, binding or encoding around it |
| `validateClientSide()` on a real generated command proxy | Which drafts the browser refuses before any request | That the server accepts the draft, or any rule that exists only on the server |
| Real proxy call against a stubbed `fetch` | The request the proxy sends, and how the caller treats the envelope the stub returns | That a server would return that envelope: the rule, status code, authorization and route are the stub's invention |
| Stubbed proxy method (execute, perform, subscribe) | What the caller does with that result | Local validation, the request and change tracking, which the stub skips |

Do not combine them into a false proof:

- A canned refusal from a stubbed `fetch` or a stubbed proxy method is not evidence that the rule exists. Prove the rule where it runs.
- The proxy's asynchronous validate and its execute reach the server for every draft the local rules accept. Neither belongs in a spec that must pass with no backend unless `fetch` is stubbed.
- A stubbed `fetch` does not feed an observable query's subscription over a socket or event source. Stub the subscription.
- Do not assert the same rule at two layers. The client mirror gets one case per rule the screen depends on; the server rule is proven once in the pipeline.

See Generated command client validation and Proxies against a stubbed fetch in your language reference for the exact calls, what the client reads from a response, and the members that do not exist.

## How a given context behaves

The `given` helper takes a context type and a callback and returns the body of a suite. See Given context lifetime in your language reference when a spec passes alone but fails with its siblings, when a context constructor receives `undefined`, or when choosing between per-test and per-suite setup.

- **One context per suite.** When the runner collects the file, the helper constructs the context once and passes it to the callback, which registers hooks and tests. Every test in the suite shares that instance.
- **Construction happens at collection.** Construction happens before any test in the file runs. A global replaced, a clock faked or a module function stubbed in the constructor is already in effect while earlier suites run. If it is restored after the first test, it is also gone for the remaining tests. Keep the constructor to plain object construction (the subject, its doubles, constant inputs) and install such replacements in a setup hook.
- **Per-test setup repeats the action on the same instance.** Anything an observation counts or reads, such as a double's recorded calls or a recorder's list, accumulates unless that hook clears it. A test that passes only because a sibling populated shared state is a false green.
- **Register synchronously.** The helper does not await its callback; register the hooks and tests before returning. Await asynchronous work inside hooks.
- **Do not depend on a suite object.** Use a parameterless constructor for a context that only holds test state; not every runner supplies a suite object.

## Default path

1. **Copy the neighbors.** Match their suite helper, assertion and double APIs, fixtures, and file naming.
2. **Match discovery.** Check that the path matches an include and no exclude in the owning project. Keep fixture files outside discovery.
3. **Arrange.** Put the subject, doubles, and inputs in suite locals. Use a named context when several files share that arrangement; the context never performs the action.
4. **Act once per test.** In per-test setup, reset state and recorded calls used by observations, then run the action. Await asynchronous work and store the result or failure for assertions.
5. **Observe.** Write one read-only assertion per test. Assert a result or a recorded effect at a collaborator boundary, not an internal call. Use literal expectations.
6. **Clean up.** Restore per-test method, global, and clock replacements during teardown. Prefer an injected collaborator over replacing imports; see Test doubles in your language reference for file-scoped and per-test module mocks.
7. **Prove it runs.** Run the owning project focused on the file. Confirm the new tests are listed by name and pass. Temporarily break the behavior to see them fail, then restore it. For an empty run, check the project, include and exclude patterns, and name filters independently.

**Example.** To specify that a shipping-cost calculator charges the minimum fee for a parcel without weight, no context class is needed. Per-test setup calls the calculator with weight zero and stores the cost, and one test asserts that the cost equals the minimum fee. Expected: one passing test, "should charge the minimum fee".

**Example.** To specify that a serializer keeps an empty collection, pass an object with an explicitly empty list. Deserialize its serialized form and deep-compare the returned list with an empty list. Specify a missing member in a separate case only if its contract differs. Compare JSON by parsing both sides and using deep equality: key order follows insertion, so string equality fails on equivalent documents.

## Capability catalog

The syntax for every item is in your language reference.

### Runner and discovery

- **Package or workspace test project**: use the owning configuration so the existing environment and setup apply; in a workspace, run the owning package's test script from its folder when that script starts the runner, or the configured root runner with a project or path filter when the package has none. Read the script before passing it a filter: only a script that forwards its arguments to the runner accepts one.
- **Global or imported suite functions**: match neighboring specs; binding these functions is independent of file discovery.
- **Include and exclude patterns**: use the configured single-file form for one outcome or a directory for several; check extensions, suffixes, and fixture exclusions separately.
- **Environment**: use the project's default; select a file-level environment only when that file needs browser facilities.
- **Integration configuration**: follow the separate project and file patterns for cases that need real infrastructure; keep these isolated specs out of it.
- **Setup file**: load metadata support and install the package's assertions and plugins before specs import the subject.
- **Spec type configuration**: include the declarations for the assertions and any globals the project uses; runtime setup alone does not declare types.
- **File isolation**: keep files isolated when mocking imports, so one file cannot depend on a module evaluation from another.
- **Focused run**: select the owning project and the file or folder; check the collected cases when filtering by name.
- **Coverage exclusions**: keep spec folders, build output, and declaration files out of the coverage report.

### Structure

- **Given helper**: use the adjacent specs' plain or suite-aware helper to construct one context per suite; see The given helper for the published helper and when to define one.
- **Context class**: exposes the subject, doubles, and inputs; name it for the state it establishes and use it when several files share arrangement.
- **Context arrange method**: a method on the context for asynchronous arrangement (generating keys, opening a temporary resource), awaited in a setup hook, with a matching release method awaited in teardown. Use it when arrangement cannot be synchronous.
- **Context inheritance**: a context can extend another to add one condition. Use this when outcomes differ by one precondition.
- **Plain suite**: a suite without a context, with local variables. Use it when nothing is shared.
- **Fixture module**: share pure input builders or constants instead of a context class when no shared state is needed.

### Hooks

- **Per-test setup**: the default home of the action and of clearing every double the observations inspect.
- **Suite setup and suite teardown**: act once in suite setup and release in suite teardown when the context holds something expensive or single-use, such as a scenario that cannot run after disposal. Observations must then be strictly read-only.
- **Per-test teardown**: restore replaced methods, fake clocks, and globals; unregister per-test module mocks for future imports.

### Assertions

- **Value assertions**: use strict equality for simple values, deep equality for structures, and boolean, empty, containment, length, type, or negated checks to express the result directly.
- **Absent value**: use an assertion that accepts absence, rather than invoking an assertion on the missing value itself.
- **Synchronous error**: assert that invoking the action throws; check the error type or stable identifier rather than prose unless the text is the contract.
- **Asynchronous outcome**: await the fulfilled or rejected assertion; an unawaited assertion can appear to pass without proving the outcome.
- **Recorded calls**: check the call count, positional arguments, or whether an owned collaborator received the expected arguments; inspect the first, last, or indexed call when order matters.
- **Partial argument match**: match only the consequential parts of an argument when the other fields are incidental.
- **Call-assertion plugins and runner matchers**: use the fluent call or value assertions only when the package has the matching setup and style.

### Test doubles

- **Stub or function mock**: set a return, fulfillment, rejection, thrown error, or custom implementation to control an owned collaborator's response.
- **Argument-specific behavior**: vary a double's response by input when the subject depends on that distinction.
- **Sequential behavior**: vary responses by call or configure a one-shot response when the behavior depends on call order.
- **Spy or fake**: record boundary calls with or without replacing the implementation.
- **Stubbed instance**: use prototype-based method stubs when the constructor should not run; supply constructor-initialized members separately if needed.
- **Clear history**: clear recorded calls before repeating an action without changing the configured response.
- **Reset behavior**: clear configured responses when behavior should not carry over between tests.
- **Restore originals**: put back real methods and globals that a test replaced.
- **Global replacement**: use a restorable double when the subject reads a global directly and cannot accept a collaborator instead.
- **File-scoped module mock**: install it before imports in an isolated test file when every case needs the same replacement.
- **Partial module mock**: keep the other exports real when only one needs replacing.
- **Per-test module mock**: register before importing the subject and unregister in teardown for future imports, not to change previously imported bindings.
- **Module cache reset**: clear cached evaluations when a subsequent import must reload the subject with different dependencies.
- **Boundary rule**: substitute only collaborators you own. Never substitute an event store, read-model store or command pipeline, because the substitute proves only itself; that promise belongs to `cratis-specifications-exercise-backend` or `cratis-arc-testing-typescript`.

### Time

- **Fake clock**: install it in setup for debounce, polling, and timeouts; advance by a duration, letting pending asynchronous work settle between timers, and restore real time in teardown.
- **Partial faking and start time**: fake only the named timer functions, or set the fake clock's starting time. Use it when the subject also awaits real I/O or reads the current date.
- **No sleeping**: never wait on real time; advance the fake clock or await the subject's own completion signal, because a sleep bakes today's latency into the suite.

### Metadata and decorated code

- **Metadata polyfill**: code that reads decorator metadata (fields, concepts, commands, serialization) needs the polyfill the package's entry point loads, loaded first by the setup file. Without it, a decorated class fails on a missing metadata function or its metadata reads come back empty.
- **Decorator compilation**: match the application's decorator mode, metadata emission, and field semantics in the test project so decorated code behaves the same in both.

### Arc command decision

- **Direct handler call**: construct the command, assign its fields, and supply every parameter explicitly in declared order; see Arc command decision in your language reference.
- **Unmarked preparation**: pass the prepared value first when it is not bound to a typed parameter.
- **Typed preparation**: pass each prepared value at its marked position when preparation is bound by type.
- **Concept values**: pass the domain values the handler expects and assert its in-memory result, not the encoded client response.

## When a result cannot be trusted

| Symptom | Cause | Fix |
| --- | --- | --- |
| No files or no cases found | Project selection, file filters, name filters, or registration | Check the owning project, include and exclude patterns, and name filters separately; confirm tests are registered |
| Green although the subject is broken | An unawaited promise assertion, or an observation fed by a sibling's action | Await the assertion; act in per-test setup |
| Passes alone, fails with siblings or other files | Shared context state, or a double, mock, global or clock that was not restored | Clear doubles in per-test setup; restore in teardown |
| A "called once" observation sees more calls when the suite runs | The double lives on the shared context and its history is never cleared | Clear its history in the per-test setup that acts |
| An assertion extension is missing | The setup file is missing or did not install the extension | Check setup for the owning project |
| An assertion cannot start from an absent value | It requires a value to invoke it on | Compare for absence first |
| Context constructor has no suite object | The runner did not pass one | Use a parameterless context constructor |
| A metadata function is missing, or field reads come back empty | The metadata polyfill is not loaded | Load it first in the setup file |
| Decorators do nothing, or decorated metadata is missing in specs only | The runner's transform does not compile decorators the package's way | Use the package's transform configuration |
| A module mock records zero calls | The subject already loaded the real module or a different mock | Inject the collaborator, or isolate the file and install the mock before importing the subject |
