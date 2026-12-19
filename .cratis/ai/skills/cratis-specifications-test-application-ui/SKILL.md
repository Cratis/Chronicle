---
name: cratis-specifications-test-application-ui
description: Use when a frontend author must prove what an Arc React screen decides, for example that a draft survives a refused command, that a successful submit closes or navigates, or that a control responds to input. Not for real-browser interaction evidence or live command-to-row delivery (use cratis-specifications-observe-ui), backend command or projection behaviour (use cratis-specifications-exercise-backend) or plain non-UI TypeScript logic (use cratis-specifications-test-typescript-behavior).
compatibility: Requires the application's frontend test project and its installed runner.
---
<!-- cratis-ai-managed: skills/cratis-specifications-test-application-ui/SKILL.md -->

# Test application UI behaviour

## Contents

- What it is
- When to use it
- What a spec proves
- How it behaves at runtime
- Default path
- Capability catalog
- Pitfalls
- Related skills

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## What it is

An application UI spec proves a decision a screen makes: what it keeps, closes, navigates to, publishes or shows after a command or query answers. Cratis ships no UI test package or harness. The specs are a convention over the application's own runner: the same `for_<Unit>/when_<situation>` folder shape and `given` contexts as every other Cratis spec, Arc's own result types as the fakes, and no server.

## When to use it

- **Spec the view model** (default): the behaviour lives in a view-model class (a submit that closes a dialog, keeps a draft on refusal, guards a double click). Construct it directly with fake collaborators; nothing renders.
- **Spec a small pure function** the screen calls (for example a helper that runs a command and reverts an optimistic change on failure). Pass a fake that resolves to a command result.
- **Render the component** only for behavior the view model cannot show. Use static markup for an initial app-owned output contract; mount for provider-driven gating, routing or DOM interactions. Query by accessible role and name; use a browser when the assertion depends on browser behavior.
- **Not this skill**: browser evidence for focus, keyboard or portals, or live command-to-row delivery (see `cratis-specifications-observe-ui`); backend decisions; logic with no UI.

## What a spec proves

A UI spec proves what the screen does with the result the spec supplies. It does not prove that the backend returns that result, that a rule exists, or that the request is well formed. See What each spec proves in your language reference.

- The real execute first runs the command's client rules and required-property checks, returning a validation failure without a request; on success it resets change tracking. A stubbed execute does neither.
- To prove what a form refuses with no backend, call the synchronous client-side validation on a real generated proxy. Asynchronous validate and execute contact the server once local checks pass; never call them unstubbed.
- A rule only the server can evaluate belongs in a backend spec, not behind a canned refusal.

## How it behaves at runtime

- Generated command proxies post over HTTP. Query proxies fetch over HTTP; observable queries receive pushes (the Arc host defaults to Server-Sent Events; WebSocket and polling are configurable). A spec replaces the proxy's execute, perform or subscribe, so nothing goes over the wire.
- Command outcomes and caught request failures resolve as results: branch on flags for refusals, server exceptions, unknown routes and failed fetches. Setup can throw before the request is caught (for example, a missing origin or a throwing headers callback); a collaborator can also throw. Test rejection separately when the screen handles it.
- The client takes a result's flags exactly as given and derives none. A hand-built failure must also say it did not succeed, or success callbacks run.
- Validation results carry `members` (field paths). A command form shows a message on a field when a member equals the field's property name or is a dotted path under it, case-sensitive.
- An unauthorized result whose reason is `NotAvailable` or `Suspended` is the availability signal; any other unauthorized result is a plain authorization failure. Unauthorized callbacks fire for all three.
- Query results carry data, success, authorized, valid, exception and ready flags, validation results, paging and, for observable list queries, an optional change set. Observable queries deliver each result through a subscription callback.
- Query hooks cache. Non-suspense hooks share a query-instance cache from context (a module-level default without a provider) that keeps an entry for a retention period after the last unmount. Suspense hooks keep module-level resources. Initial results with exceptions or denied authorization reach the query boundary; for observable suspense, not-ready pushes are ignored and failures after the first ready, authorized result do not reach the boundary. Without a per-spec reset one spec's result leaks into the next.
- In the app, a dependency container constructs each view model, makes it observable and calls its lifecycle hooks (props, route params, query params, props changed, detached). In a spec you call the constructor and the hooks yourself.
- The Arc host fetches the current identity and provides configuration, messenger, query cache and command scope through context; an availability provider subscribes to which parts are unavailable. A mounted spec supplies fixed context values instead.
- The DOM test environment has no layout: resize observers, sizes and scroll positions are absent, so components that measure need a stub.

## Default path

1. Put the spec next to the view model. `for_<ViewModel>/given/<context>` builds the view model once per suite with a fake for each injected collaborator (command proxy, dialog context, messenger, the app's navigation abstraction) and resets them before each test.
2. Stub the command proxy's execute to resolve to the result the case needs. See Command results in your language reference.
3. One file per situation, `when_<situation>` (or `and_<detail>` under a `when_` folder). Act once, await the async work, then assert one observable outcome per `it`.
4. For a submit, cover success (closes with `Ok` or navigates, publishes), each consequential refusal (stays open, keeps the draft, shows the reason), generic failure, and duplicate clicks while pending. If the screen handles rejection, prove it clears busy state and allows another attempt.
5. Assert outcomes the user sees or the app depends on (dialog result and response, navigation target, published message, draft values, field messages), not incidental calls.
6. Reset the spec's own stubs, timers and caches; suites can share module state.
7. For rendering off the default path, supply only the context the control reads and assert app-owned output or behavior. See Rendering specs in your language reference.

Done when the affected specs, lint and type check pass and inverting a faked result makes its assertion fail.

## Capability catalog

### Runner and structure

- **Runner**: the app's own runner with Mocha-style suites, should-style assertions, stubs and spy assertions. See Runner and structure in your language reference for the setup file and configuration.
- **Placement**: `for_<Unit>/when_<situation>` for non-rendering specs; rendering specs run in the DOM environment.
- **given contexts**: built once per suite; register per-test resets inside them. Cratis exports no `given` for UI specs, so the app owns one. Exclude `given` folders from spec collection.
- **Async**: await the action (command, query, interaction) before asserting.
- **Cleanup**: unmount rendered trees after each spec, usually in the setup file.

- **Lint and type check**: run the app’s non-fixing lint and type-check gates in addition to the affected specs.

### Command results (fakes)

- **Success**: the shared empty result; for the happy path. Never mutate it.
- **Success with response**: a successful result carrying a response, deserialized with the proxy's response type (list flag for list responses); when the screen reads the response.
- **Validation failure**: validation results, each with severity, message, `members`, state, and optional reason and reason detail; to prove field messages and draft retention.
- **Validation severities**: unknown, information, warning, error. Without arguments only errors block on the client; a command that declares a blocking severity also blocks everything at or above it, whatever the caller allows.
- **Validation reasons**: rule (default), concurrency violation, constraint violation, validator failed, dependency unavailable, malformed request, framework failure. The `Required` detail marks a missing required value.
- **Exceptions**: a failed result with exception messages; for the generic failure path.
- **Unauthorized**: not authorized and not successful; for a permission refusal.
- **Not available / suspended**: unauthorized with reason `NotAvailable` or `Suspended`; for availability gating.
- **Missing handler**: a failure flagged as having no handler; only when the screen reacts to it.
- **Retryable**: a failure flagged retryable; when the screen offers retry.
- **Error code**: a stable code on a failure; when the screen maps codes to messages.
- **Callbacks**: on success (response), on failed (result), on exception (messages, stack trace), on unauthorized, on not available, on suspended, on validation failure (results). Each runs only when its flag matches and returns the result for chaining; spec the screen through them.
- **Warning confirmation**: execute with an allowed severity or with ignore-warnings; assert the re-submit passed it.
- **Factories vs envelopes**: factories exist for success, exceptions and validation failure; build the rest from a result envelope.

### Real command client (off-path)

- **Real execute over a stubbed HTTP layer**: to prove client rules, required-property messages (`<name> is required`, member = property) or the change-tracking reset on success.
- **Client-side validation only**: returns the client result synchronously without a request.
- **Server validation**: runs the client checks, then posts to the command's validate route without executing.
- **Change tracking**: has changes, revert changes, set initial values, set initial values from current values, clear, property-changed callback.

### Query results (fakes)

- **Empty**: successful around a default value; for "no data".
- **With data**: data, paging and flags from an envelope; for populated screens and paging.
- **Validation failure**: built from the query instance, which supplies default value, model type and list flag.
- **Unauthorized**, **no success**, **exceptions**, **not available**, **not ready**, **retryable**, **error code**: for each error or waiting state the screen shows.
- **Has data**: true for a non-empty list or any present object.
- **Change set**: added, replaced and removed items on a list result; only when the screen reads it.
- **Change stream**: push successive observable list results to prove additions, replacements and removals. Test server-supplied deltas and key-based snapshot diffs when the screen relies on them.
- **Observable updates**: invoke the captured subscription callback with successive results; prove the view model unsubscribes when detached.

### Query hooks (mounted only)

- **Snapshot hook**: assert the result on load and after an explicit refresh; stub the proxy's perform operation.
- **Paged snapshot hook**: drive page or page-size changes and assert the new result and paging state.
- **Observable hook**: push successive results through the proxy's subscription callback to exercise live rendering.
- **Paged observable hook**: drive page, size or sorting changes and deliver results to the active subscription.
- **Suspense snapshot hook**: keep the request pending to test the loading fallback, then resolve it or deliver an initial error.
- **Paged suspense snapshot hook**: repeat the suspense checks when pagination selects a different resource.
- **Suspense observable hook**: distinguish not-ready pushes, initial errors, and updates after the first ready, authorized result.
- **Paged suspense observable hook**: test loading and delivery when switching to a different page or size.
- **Snapshot enablement (`isEnabled`)**: a disabled non-suspense hook skips automatic fetching and exposes an empty result; test transition to enabled without calling hooks conditionally.
- **Snapshot deadline (`timeoutMs`)**: bound a non-suspense request or override the deadline when explicitly refreshing; settle a stalled request as a failure rather than asserting a rejected refresh promise.
- **`QueryWhen`**: the generated conditional snapshot wrapper for regular, paged and suspense calls; use it when the screen must wait for a precondition.
- **`ObservableQueryWhen`**: the corresponding observable wrapper; test that a disabled query does not subscribe.

### Collaborators of a view model

- **Dialog context**: the request plus a close callback; assert the dialog result (`None`, `Yes`, `No`, `Ok`, `Cancelled`) and response.
- **Dialogs service**: show (resolves to result and response), show confirmation (title, message, buttons `Ok`, `OkCancel`, `YesNo`, `YesNoCancel`; resolves to a result), show busy indicator (returns an indicator whose close reports `None`).
- **Messenger**: assert a published message by type, or subscribe a real messenger by message class.
- **Navigation**: Arc's navigation abstraction only reports URL changes; invoke its callback. To prove where the screen navigates, inject and fake the app's own navigation abstraction.
- **Local storage**: the real storage cleared per spec in the DOM environment, otherwise a fake with the members used.
- **Command scope**: fake only the operations the view model consumes; mount the real scope only for grouping or callback behavior.
- **Register a command**: include it in the scope's local batch.
- **Remove a command**: exclude it from the batch and clear its tracked failures.
- **Register a query**: supply the registration member when a hook needs it; do not expect registration alone to refresh queries after a command.
- **Execute a batch**: run changed local commands in order and return their results; a rejection exits the batch.
- **Revert changes**: restore local command values without executing.
- **Command state**: read dirty and busy state to drive buttons and progress; use the change and performing notifications when the screen wires them up.
- **Scope failures**: per-command validation and exception maps are local; presence flags and aggregated lists also include child scopes.
- **Before execute**: observe the command just before it runs.
- **Success**: observe the command and its successful result.
- **Failed**: observe an unsuccessful resolved result before its specific failure callbacks.
- **Unauthorized**: react to a failed result flagged as unauthorized.
- **Validation failure**: react to a failed result flagged as invalid.
- **Exception**: react to a failed result flagged as containing exceptions.
- **Scope nesting**: inspect the parent or register a child when testing nesting; a parent command scope does not execute the child's batch.
- **Query scope busy state**: read whether this scope or its children have work pending; its callback reports local work.
- **Notify query start**: mark a tracked query as pending; overlapping work keeps the scope busy.
- **Notify query completion**: balance a start notification when the tracked work settles.
- **Props, route params, query params**: pass them to the constructor where the binding would.
- **Lifecycle hooks**: call handle props, handle params, handle query params, props changed and detached yourself.

### Isolation and reset

- **Instance stubs from a given context**: reset history before each test; restoring puts the real network method back.
- **Prototype stubs and per-test stubs**: use a dedicated sandbox and restore only the stubs it owns after each spec.
- **Fake timers**: restore real timers after the spec; see `cratis-specifications-test-typescript-behavior` for setup and cleanup.
- **Suspense caches**: clear both suspense caches after unmounting.
- **Query-instance cache**: provide a fresh one per mounted spec and dispose it after unmounting.
- **Shared transport state**: reset the shared observable-query multiplexer and query HTTP-method resolution when a spec reaches a stubbed transport.
- **Identity cache**: clear the root identity provider cache when a spec lets identity be fetched.
- **Command form development warnings**: not switchable from a spec; silence the console warning in that spec if it is noise.

### Rendering (off-path)

- **Static markup**: render an initial tree without mounting, for an app-owned markup contract only.
- **Components provider**: supply the configuration the control uses; enable the toaster only for toast assertions.
- **DOM testing library**: render, render a hook, screen queries by role and name, act, waitFor, fire events.
- **Fixed context values**: Arc configuration (a provided value replaces every default), query-instance cache, availability, identity, dialog context, dialog components, memory router.
- **Availability gate**: unknown availability shows the loading slot; a suspended part shows the suspended slot (falling back to unavailable); otherwise unavailable; available shows the children. A named part asked with arguments asks the server unless availability is set to everything; stub that query when testing argument-dependent gates.
- **Available items**: a list filtered to items whose part is available.
- **Role gate**: invalid configuration is forbidden before loading; otherwise resolve identity, require authentication and any listed role, then apply the optional predicate. Missing details, a thrown predicate or any predicate result other than true denies.
- **Hooks build their own proxies**: stub the proxy class's prototype, not an instance.
- **Query boundary**: loading fallback, error fallback or an error callback told whether the query failed or was unauthorized.
- **Message hooks**: on-message and send-message inside a messenger scope that bubbles up or trickles down.
- **View-model component**: mount under the MVVM root and a memory router, register fakes for the view model's own dependencies in the container, and fake confirmations and busy indicators through dialog components. Custom dialogs stay on the view-model path.
- **Layout stubs**: resize observer and scroll-into-view for components that measure or scroll.

## Pitfalls

- Asserting before awaiting the submit passes on the pre-submit state.
- Do not use a rejection to simulate a resolved refusal or fetch failure; separate the two paths.
- A validation result whose member differs in case or name from the property shows on no field.
- A hand-built failure left marked successful runs success callbacks.
- Forgetting to clear caches or restore prototype stubs makes later spec files order-dependent.
- Mounting to test a decision the view model owns makes the spec slow and brittle.
- Application specs and Storybook builds do not run story `play` functions. The interactive preview can run them; use a browser story test run as the gate.

## Related skills

- `cratis-specifications-observe-ui` for browser interaction evidence and a live check that a real command reaches the user-visible row.
- `cratis-specifications-test-typescript-behavior` for non-UI TypeScript specs and `given` contexts.
- `cratis-specifications-exercise-backend` for backend command, query and projection behaviour.
- `cratis-arc-react-separate-view-model` for how view models get their collaborators.
