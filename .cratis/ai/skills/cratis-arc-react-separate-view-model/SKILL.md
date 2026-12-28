---
name: cratis-arc-react-separate-view-model
description: Use when a React screen's behaviour belongs in an Arc MVVM view model class - orchestration, derived state, injected collaborators (dialogs, messaging, identity, storage), route or query parameters. Not for a screen that only binds a query or command with simple local state (use cratis-arc-react-bind-slice) or for building the dialog components themselves (use cratis-components-coordinate-feedback).
compatibility: Requires @cratis/arc.react.mvvm, tsyringe and react-router-dom in an Arc React app with decorator metadata enabled.
---
<!-- cratis-ai-managed: skills/cratis-arc-react-separate-view-model/SKILL.md -->

# Separate a view model from a React view

## Contents

- What it is
- When to use it
- How it behaves at runtime
- Default path
- Capability catalog
- Pitfalls
- Related skills

Read `references/<language>.md` for the project's SDK (Node server `package.json` → typescript); only the project's languages are installed. Arc MVVM exists only for React front ends, so its syntax is in the typescript reference whatever SDK the backend uses; no backend SDK takes part. This file names that reference's sections (for example, see Dialogs in your language reference). Names in examples are illustrative.

## What it is

Arc MVVM moves a screen's behaviour into a plain class, the **view model**, and leaves the component as rendering plus event wiring. Binding the component with `withViewModel` creates the view model through dependency injection, makes it observable, re-renders the view when observed state changes, and keeps one instance for the lifetime of the mounted view. The class uses no React, so it can be constructed and specified without mounting anything.

## When to use it

Stay with hooks in the component for a small screen (`cratis-arc-react-bind-slice`). Extract a view model when any of these hold:

- Three or more pieces of interrelated local state, or state kept in sync by effects.
- Derived values computed from other state.
- Orchestration: a command followed by a dialog, a message or another command.
- State is passed down through several components only so that a distant one can read or change it (prop drilling).
- The behaviour needs a collaborator (dialogs, messaging, identity, storage) or must be specified without React.

A **pure module** (plain functions over plain data, with its own specs) is the lighter alternative when the logic is deterministic and needs no observable state or collaborators. Trivial presentational components need neither.

## How it behaves at runtime

1. **Creation.** On mount the binding creates a child dependency container for this view instance, registers the per-view values (props, route and query parameters, dialogs, the nearest messenger, command and query scopes, dialog context) and resolves the view model from it. The view renders nothing until the view model exists.
2. **Observability.** Every property present on the instance becomes observable (plain objects, arrays, maps and sets deeply; class instances only by reference), every getter becomes computed and every method an action. Actions are not enforced, so methods and async continuations may assign state freely.
3. **Initial input.** Right after construction, `handleProps`, `handleParams` and `handleQueryParams` are called once, in that order, when implemented.
4. **Rendering.** The wrapped render runs inside an observer: it re-renders when an observable it read while running changes, including values it destructures from the view model. Only that render is observed, not the renders of child components. Reactions are deferred to a microtask, so a change made while React renders another component does not update it mid-render.
5. **Updates.** Props that differ by deep equality call `handleProps`; committed props that differ by shallow identity call `propsChanged(next, previous)`; changed route parameters call `handleParams`. Query-string changes after creation are not delivered: the change check never sees a difference, so `handleQueryParams` effectively runs once.
6. **Proxies and scopes.** Generated commands and queries from the view's container get the host's microservice, API base path and origin and count as in use for the enclosing slice scope, but neither joins the command scope. Commands get the host's header callback (through the global fallback, or the root's request defaults when `Arc` has a `locale`); snapshot queries get it only when `Arc` has a `locale`. The command and query scopes are injected once, as current at creation; a scope component mounting with the view still provides an inert placeholder then.
7. **Disposal.** On a real unmount the binding calls `detached()` and disposes the child container. In development mode disposal waits one timer turn, so React StrictMode's effect replay keeps the same instance.

## Default path

1. **Host.** Enable decorators and decorator metadata in the compiler configuration, load the Arc package first in the entry module (it loads the reflection polyfill), and add the Arc metadata plugin when building with Vite. Render the `MVVM` provider once inside the `Arc` provider and keep every bound view inside a React Router router. See Host and build setup in your language reference.
2. **View model.** In a module without markup, write a class that extends nothing, marked with tsyringe's `injectable` decorator when it has constructor parameters. Give every field an initial value, expose derived state as getters and user actions as methods, and take generated proxies and collaborators as constructor parameters. See View model and view.
3. **Bind.** Export the component `withViewModel` returns for the view-model class and a render function. Read view-model state inside that render and wire events to view-model methods. Never construct the view model yourself.
4. **Inputs.** Take initial values through the `props`, `params` and `queryParams` decorators; implement `IHandleProps` and `IHandleParams` for values that change while mounted. Route and query-string values are strings: parse and validate them. See Props and Route and query parameters.
5. **Server calls.** Call `execute()` on injected commands that no command scope must track, and `perform(args)` on injected snapshot queries that need no host headers. Otherwise create the command with its generated hook in the view and pass it in, or take the query from `IQueryProvider`. Read a live collection with its generated hook in the view and pass the data to the view model. See Queries and commands in a view model; it also covers a query called repeatedly (which request is cancelled, and when an older answer can still arrive) and what a raw subscription delivers when an argument is missing or rejected.
6. **Cleanup.** Keep every subscription and timer handle in a field and release it in `detached()` (`IViewModelDetached`). See Lifecycle and cleanup.
7. **Lint and specs.** Enable the Arc ESLint plugin's recommended config, and specify the view model by constructing it directly with fakes. See Lint and specs.

Done when the view re-renders from view-model state, the view model contains no hooks, markup or browser globals, lint passes, and the view-model spec runs without React.

## Capability catalog

### Host and build

- `MVVM` provider: configures MobX application-wide and registers the shared services; once, near the root.
- `mobx` property (`MobxOptions`): overrides the app-wide MobX configuration; leave unset in production code.
  - `enforceActions`: `never` here (methods and async continuations assign freely); `observed` or `always` warn on writes outside actions. Only to hunt stray writes.
  - `reactionScheduler`: microtask-deferred here; replacing it brings back updates in the middle of another component's render.
  - `observableRequiresReaction`: warns on observable reads outside a tracked render; in development, finds reads that will not re-render.
  - `computedRequiresReaction`: warns when a getter is read untracked, where it is recomputed on every read.
  - `reactionRequiresObservable`: warns when a tracked render reads no observable state.
  - `disableErrorBoundaries`: lets errors thrown in reactions propagate uncaught; debugging only, MobX does not recover.
  - `safeDescriptors`: on by default; off makes observable members replaceable, for test spies.
  - `isolateGlobalState`: separates this MobX from another bundled MobX copy on the page; only when they conflict.
  - `useProxies`: accepted, no effect.
- `Bindings.initialize()`: registers the shared services without the `MVVM` provider; only for a non-React harness. It configures no MobX, router or per-view dialogs.
- `EmitMetadataPlugin` (from `@cratis/arc.vite`): emits constructor metadata under Vite. Options: `fileRegEx` (matches `.ts` only by default; widen it when decorated classes live in `.tsx`), `tsconfigPath` (when the config is not `tsconfig.json` in the working directory), `contentRegEx` (the decorator-detection pattern; rarely changed).
- Browser only: initialization touches local storage and the document; not a server-rendering provider.

### Binding

- `withViewModel`: takes the view-model class and a render function that receives the view model and props (`IViewContext`); returns the component. One view model per mounted component instance; remounting (a new key) creates a new one.
- `injectable` decorator (tsyringe): required on a view model or collaborator with constructor parameters. Tokens are runtime classes; the `I*` services are abstract classes, so they work as tokens, while a TypeScript interface does not.
- Application services: register in the shared container before the view mounts; a view model can inject them.
- `observer`: re-exported MobX boundary for a leaf child that reads view-model state itself; import it from the MVVM package, never from the MobX packages.
- `WellKnownBindings` (`props`, `params`, `queryParams`): the tokens behind the parameter decorators; inject by token only in a collaborator resolved through the view's container.
- `MVVMContext`, and the exported parameter-type keys: internal plumbing; no application use.

### Inputs

- `props` decorator: the props object at creation.
- `params` decorator: route parameters at creation. Typed as a class, they fill that class's `field`-decorated properties; otherwise the raw strings arrive. Only types with a registered converter (`Guid`, `Date`) are converted; numbers and booleans stay strings, so declare them as strings and parse.
- `queryParams` decorator: query-string values at creation, filled the same way.
- `IHandleProps` → `handleProps(props)`: at creation and whenever props differ by deep equality. A new function instance each render counts as a change; a new object with equal content does not.
- `IPropsChanged` → `propsChanged(next, previous)`: after a commit whose props differ by shallow identity (the key set, or the identity of any value); not at creation. Use when the old value matters.
- `IHandleParams` → `handleParams(params)`: at creation and when route parameters change; for a view reused across route keys.
- `IHandleQueryParams` → `handleQueryParams(queryParams)`: at creation only in practice; see Pitfalls for following later changes.
- `IViewModelDetached` → `detached()`: on unmount; release subscriptions and timers.

### Injectables

Per view unless marked shared.

- Generated command proxies: `execute()` and the command instance API (`cratis-arc-react-bind-slice`).
- Generated snapshot query proxies: `perform(args)`.
- Generated observable query proxies: `subscribe(callback, args)` returns a subscription with `unsubscribe()`; safe for a single item. See Pitfalls for collections.
- `IQueryProvider` (shared): `get(QueryType)` returns a query configured with the host's microservice, base path, origin and header callback; use it for a snapshot query whose server needs the host's headers.
- `setHttpHeadersCallback(callback)` on an injected command or query: supplies headers the server needs when neither the generated hook nor `IQueryProvider` provides them.
- `IDialogs`: see Dialogs below.
- `IMessenger`: the nearest messenger scope, else the application's.
- `ICommandScope`: the nearest command scope: `parent`, `hasChanges`, `isPerforming`, `hasValidationFailures`, `hasExceptions`, failures and exceptions per command and aggregated, `execute()`, `revertChanges()`, `addCommand(command)`, `removeCommand(command)`. Injected as at creation and possibly an inert placeholder: never register commands on it in the constructor; let the command's generated hook in the view join the current scope, or register from the view with cleanup. `addQuery` changes no scope state; `addChildScope` is plumbing. Its state is not observable; copy what the view shows into fields.
- `IQueryScope`: the nearest query scope at creation: `parent`, `isPerforming`, `notifyPerformingStarted()`, `notifyPerformingCompleted()`, and `addChildScope` (plumbing). It may be an inert placeholder; when the enclosing scope's indicator must cover a query, run it through its generated hook in the view.
- `DialogContextContent` (from the Arc React dialogs module): `request` and `closeDialog(result, response?)`; for a view model behind a dialog component.
- `IIdentityProvider` (shared): `getCurrent(DetailsType?)` resolves to the identity (`id`, `name`, `roles`, `details`, `isSet`, `isInRole(role)`, `refresh()`). Fetched once and cached; call `refresh()` after the user's identity changes. Pass a details class with `field`-decorated properties for typed details. See Identity.
- `ILocalStorage` (shared): the browser's local storage (`getItem`, `setItem`, `removeItem`, `key`, `clear`, `length`). See Local storage and navigation.
- `INavigation` (shared): `onUrlChanged(callback(url, previousUrl))`; a coarse signal, see Pitfalls.

### Messaging

- `IMessenger.publish(message)`: delivers a class instance to subscribers of exactly that class in the current scope.
- `IMessenger.subscribe(MessageType, callback)`: returns a subscription; unsubscribe in `detached()`.
- `bubbleToParent` (off by default) and `trickleDownToChildren` (on by default): delivery to the parent scope and into nested scopes.
- `MessengerScope` with the `bubbleToParent` and `trickleDownToChildren` props: confines a conversation to a subtree.
- `useOnMessage(MessageType, callback, filter?)`, `useSendMessage()`, `useMessenger()`: the same messenger from function components.

### Dialogs

- `IDialogs.show(request)`: shows the dialog registered for the request's class and resolves to `[DialogResult, response?]`. Lookup walks up to ancestor view models; with no registration the promise is rejected.
- `IDialogs.showConfirmation(title, message, DialogButtons)`: resolves to a `DialogResult`; needs a confirmation renderer on `DialogComponents`.
- `IDialogs.showBusyIndicator(title, message)`: returns a handle with `close()`, but `close()` only settles the pending request and leaves the host's busy dialog open. Do not use it for work that finishes; take the view's busy-indicator hook instead.
- Busy-indicator hook (Arc React, `useBusyIndicator`) in the view: returns show and close functions over the host's busy renderer; pass them to the view-model method, start showing without awaiting, and close in a `finally`.
- MVVM `useDialog` in the view, given the request class and the dialog component: registers the request class for this view model and returns the wrapper and a show function; render the wrapper. It differs from the plain React dialog hook.
- Plain React dialog hook (Arc React `useDialog`) in the view: for a command dialog the user opens from the view when the view model plays no part in the outcome; no `IDialogs` round trip.
- `DialogButtons`: `Ok`, `OkCancel`, `YesNo`, `YesNoCancel`. `DialogResult`: `None`, `Yes`, `No`, `Ok`, `Cancelled`.
- `DialogComponents` (Arc React) with `confirmation` and `busyIndicator` renderers: provided by the host; the components come from `cratis-components-coordinate-feedback`.
- `Dialogs`, `BusyIndicator`, `DialogMediator`, `DialogMediatorHandler`, `IDialogMediatorHandler`, `DialogRegistration`, `useDialogMediator`: plumbing used by `withViewModel`; not for application code.

### Lint

- `@cratis/eslint-plugin-arc`, recommended config, composed after the project's base config; it skips recognized generated `.ts` proxies and, for `.ts` and `.tsx`, enables:
  - `@cratis/arc/no-hooks-in-view-model` by default flags bare calls named `^use[A-Z]` whose nearest named class ends in `ViewModel`; bare `use()` and member calls such as `AllRooms.use()` pass, so review them; options `classSuffix`, `hookPattern`, `additionalHooks`.
  - `@cratis/arc/no-direct-mobx-react-import` flags imports from the MobX React packages.
- Opt-in rules, not in the recommended config: `@cratis/arc/no-untranslated-literal` flags hard-coded text in JSX and label props (options `props`, `allow`), for applications moving to message catalogs; `@cratis/arc/require-typed-identity` requires identity calls to name a concrete details type.

## Pitfalls

- **Inheritance or own observable setup.** A view model that extends a class, or applies MobX setup itself, throws in development builds. Compose collaborators instead.
- **Late fields.** Only properties present when the view model is created become observable; a property first assigned later never re-renders the view. Initialize every field.
- **Reads outside the observed render.** Everything the bound render reads while it runs is tracked, including values it destructures from the view model. A value read in a child component's own render, in a callback that runs later, or in code outside the bound render is not. Pass plain values down as props, or wrap the leaf with `observer`.
- **Class instances stay plain.** Changing a property on an injected command or a class-instance item does not re-render; keep the values the view shows in view-model fields. Copy observable arrays to plain arrays for third-party components that iterate them; for a live table prefer the query-bound Components data table (`cratis-components-display-list`), which tracks its rows itself.
- **Memoization in a bound view.** Callback- and value-memoizing hooks there signal state or logic that belongs in the view model; derived state is a getter.
- **Live collections.** Prefer the view’s ordinary query hook for display: it reconstructs full lists from snapshots and deltas. A view model that needs its own subscription must release it on detach and handle both frame shapes, or require full snapshots.
- **Headers and scopes.** Injected commands and snapshot queries never join the command scope, injected snapshot queries miss the host's headers unless `Arc` has a `locale`, and injected scopes may be inert. Use the generated hooks in the view, or `IQueryProvider`, never constructor wiring.
- **Typed parameters.** With a class type, only its `field`-decorated properties are filled; undecorated properties keep their initial values and the URL values are dropped. Numbers and booleans arrive as strings; parse and validate them on mount and on every route change.
- **Query-string changes.** To follow them, remount the bound view keyed on the query string, or read them in a parent component and pass them as props mirrored by `handleProps`.
- **Messages are not state.** Delivery matches the exact class (a subclass does not reach a base-class subscription) and nothing is replayed to a later subscriber. Define each message class once.
- **Two root messengers.** A shared singleton service gets an application-level messenger that view models and the messaging hooks do not share. Publish from a view model, or pass the view's messenger to the service.
- **Navigation is coarse.** `onUrlChanged` fires on page changes while the URL differs from the one at startup, so it repeats and reports that startup URL as previous; it cannot navigate or unsubscribe. Prefer route parameters and `handleParams`.
- **Hooks, markup or browser globals in the class.** Inject the collaborator instead; lint catches only some hooks (see Lint).

## Related skills

- `cratis-arc-react-bind-slice`: the Arc host, generated hooks, the command instance API and result states.
- `cratis-components-coordinate-feedback`: the dialog components a host registers.
- `cratis-components-display-list`: live lists and tables bound to a query.
- `cratis-specifications-test-typescript-behavior`: specifying a view model without React.
