<!-- cratis-ai-managed: skills/cratis-specifications-test-application-ui/references/typescript-rendering.md -->
# Rendering specs in TypeScript

## Contents

- Environment
- Static markup
- Providers
- Gating by availability and role
- Faking what hooks call
- Query hooks and paging
- Change streams
- Query boundaries
- Messaging hooks
- Example
- Mounting a withViewModel component

Prefer the view-model spec. Use static markup for initial app-owned output, a mounted spec for DOM events, routing or gates, and `cratis-specifications-observe-ui` for real-browser behavior rather than jsdom approximations.

## Environment

- For a mounted `.tsx` spec, either the project config sets `environment: 'jsdom'`, or the file starts with `// @vitest-environment jsdom`. Keep TSX in the discovery globs in both cases.
- Use `@testing-library/react`: `render`, `renderHook`, `screen`, `act`, `waitFor` and `fireEvent`. Query by role and accessible name, and `await` `findBy…` or `waitFor` before asserting async output.
- Call `cleanup()` in `afterEach`. The setup file usually does this.
- jsdom has no layout. For components that measure or scroll, stub what is missing in the setup file:

```ts
if (!globalThis.ResizeObserver) {
    globalThis.ResizeObserver = class ResizeObserver {
        observe() { return undefined; }
        unobserve() { return undefined; }
        disconnect() { return undefined; }
    };
}
if (!Element.prototype.scrollIntoView) {
    Element.prototype.scrollIntoView = () => undefined;
}
```

## Static markup

In a Node spec, import `renderToStaticMarkup` from `react-dom/server` and render the initial tree, for example `renderToStaticMarkup(<MaintenanceNotice suspended />)`. Assert the app-owned notice is present, not the full generated markup, class names or markup of a component library. Wrap the tree in any fixed providers it reads. Static markup does not run effects, handle clicks or prove focus, portals or async updates; mount or use a browser for those.

## Providers

Wrap only in the providers the component reads. Give server-backed providers fixed context values: `IdentityProvider` fetches the current identity and `AvailabilityProvider` subscribes to an observable query.

| Provider | Value | Without it |
| --- | --- | --- |
| `ArcContext.Provider` | `{ microservice: 'maintenance', apiBasePath: '/api', origin: 'http://localhost', messenger: new Messenger() }` (`microservice` is required) | defaults: empty origin and base path, a shared messenger |
| `QueryInstanceCacheContext.Provider` | `new QueryInstanceCache()` per spec; call `dispose()` after unmounting | one module-level cache shared by all specs |
| `AvailabilityContext.Provider` | an `Availability` (see Gating by availability and role) | `Availability.everything`: everything is available |
| `IdentityProviderContext.Provider` | `{ identity, isLoading: false, clearIdentity: () => {} }` | no identity (`isSet` false, no roles) |
| `DialogContext.Provider` | `new DialogContextContent(request, closeDialog)` | no dialog context |
| `DialogComponentsContext.Provider` | `{ showConfirmation, showBusyIndicator, closeBusyIndicator }` stubs | confirmations resolve `Cancelled` |
| `CratisComponentsProvider` from `@cratis/components` | wrap the tree when it reads Components configuration; set `toaster` only for a mounted toast assertion | no toaster UI |
| A memory router from `react-router-dom` | initial entries | routing hooks fail |

A provided `ArcContext` value replaces the whole default, not just the fields you set. Include `messenger` whenever the component or its view model sends or receives messages, and any other field the component reads.

## Gating by availability and role

Availability, read by `RequireAvailable`, `useIsAvailable`, `useAvailability` and `useAvailableItems`:

- `new Availability([{ name: 'Maintenance.Planning.Schedule', module: 'Maintenance', feature: 'Planning', slice: 'Schedule', reason: Suspended }])` lists the unavailable parts; unlisted parts are available. `name` is the part identity the component asks about. `reason` is `NotAvailable` or `Suspended`.
- `Availability.unknown` is the not-yet-known state: `RequireAvailable` shows `whileLoading`.
- `RequireAvailable` shows its children for an available part, `suspended` (falling back to `unavailable`) for a suspended part, and `unavailable` otherwise.
- `useAvailableItems(items, partOf)` drops items whose part is unavailable.
- With `args` and a known part name, `useIsAvailable` asks the server through `ObserveAvailableParts` unless the value is `Availability.everything`. It is unresolved until the answer arrives. Stub the prototype `subscribe` to deliver a successful, authorized result with `data.unavailable` (an empty list admits the part and a matching entry supplies its reason), or test the context-only gate without arguments.

Identity, read by `RequireRole` and `useIdentity`:

- The value's `identity` implements `id`, `name`, `roles`, `details`, `isSet`, `isInRole(role)` and `refresh()`. Both read it as given.
- `RequireRole` checks configuration first: neither `roles` nor `allow`, or a non-array `roles`, shows `forbidden` even if identity is loading. For valid configuration, `whileLoading` wins until the identity resolves.
- Then it requires `isSet`, a match for at least one role if `roles` is provided, and a strictly true `allow(details, identity)` if `allow` is provided. With a predicate, null or undefined details deny without calling it; a throw denies too. Both rules must pass when both are supplied. Assert the relevant slot or the children, not warnings. This gate hides UI; it does not authorize the server operation.

## Faking what hooks call

Hooks build their own proxy instances, so stub their prototypes in a sandbox owned by the suite. Unmount before restoring it; do not restore the default sandbox.

```ts
const sandbox = sinon.createSandbox();

beforeEach(() => {
    sandbox.stub(UpcomingMaintenance.prototype, 'perform').resolves(queryResult<MaintenanceWindow[]>({ data: [maintenanceWindow] }, MaintenanceWindow, true));
    const execute: sinon.SinonStub = sandbox.stub(ScheduleMaintenance.prototype, 'execute');
    execute.resolves(CommandResult.empty);
});
afterEach(() => {
    cleanup();
    sandbox.restore();
});
```

- Snapshot hooks call `perform(args)`. Observable hooks call `subscribe(callback, args)`; capture the callback in the stub, push results inside `act`, and return a subscription that can be unsubscribed. A minimal `{ unsubscribe }` fake can be asserted as the return type when nothing else is read.
- `useCommand(CommandType, initialValues?)` returns the proxy, a setter for provided values and a clearer. Keep the real property operations when the UI reads the draft; stub `execute` to control the response.
- After unmounting suspense hooks, clear their caches with `clearSuspenseQueryCache()` and `clearSuspenseObservableQueryCache()`.
- `queryResult` and `commandResult` are the envelope helpers from the Command results and Query results sections of the TypeScript reference.

## Query hooks and paging

All hooks below are exported by `@cratis/arc.react/queries`. Each tuple starts with `QueryResultWithState`, then the listed controls in order. Use the generated proxy hooks for ordinary calls; use the lower-level hooks when you need their options.

| Hook | Remaining tuple members |
| --- | --- |
| `useQuery` | `perform`, `setSorting` |
| `useQueryWithPaging` | `perform`, `setSorting`, `setPage`, `setPageSize` |
| `useObservableQuery` | `setSorting` |
| `useObservableQueryWithPaging` | `setSorting`, `setPage`, `setPageSize` |
| `useSuspenseQuery` | refresh delegate, `setSorting` |
| `useSuspenseQueryWithPaging` | refresh delegate, `setSorting`, `setPage`, `setPageSize` |
| `useSuspenseObservableQuery` | `setSorting` |
| `useSuspenseObservableQueryWithPaging` | `setSorting`, `setPage`, `setPageSize` |

- Each takes the query constructor, optional arguments and sorting, and an optional enablement Boolean. For a `WithPaging` hook put `Paging` immediately after the constructor. Generated list proxies expose `useWithPaging(pageSize, …)` and `useSuspenseWithPaging(pageSize, …)`, starting at page zero; use the new request or subscription to deliver the next page after driving the control in `act`.
- Both non-suspense snapshot hooks also accept `{ isEnabled, timeoutMs }` in place of the Boolean. With `isEnabled: false`, assert the empty result and no automatic request; rerender enabled to test the resulting fetch. A positive finite `timeoutMs` is a read deadline; omit it for no deadline. `perform(args, { timeoutMs })` can override it just for that call. Hold `perform` on the proxy pending, advance the clock and assert a failed result and cleared `isPerforming`; the hook's refresh delegate does not reject for timeout. `useSuspenseQuery`'s refresh delegate invalidates the resource; it does not accept new arguments or honor a deadline at runtime.
- `QueryType.when(condition)` gives `QueryWhen` (snapshot) or `ObservableQueryWhen` (observable), with `use`, `useWithPaging`, `useSuspense` and `useSuspenseWithPaging`. Keep the same hook call on every render; rerender with a changed condition instead of calling the hook conditionally.

## Change streams

For a generated observable list proxy with `useChangeStream`, mount the consumer and capture its subscription as above. The lower-level `useChangeStream(query, args?, getKey?, sorting?, isEnabled?)` returns the latest `{ added, replaced, removed }`, not the result tuple. The optional key identifies replacements; without it a changed snapshot item appears as a removal and an addition. Exercise the path the app uses:

- Push an initial list, then a new snapshot with a stable-key update, an addition and a removal. Assert the screen's effects after each push; in delta mode the initial snapshot is all additions, and later snapshots without an explicit change set are diffed.
- For server deltas, push a result carrying `changeSet` after the initial list. The supplied change set takes precedence over a computed diff. An empty `data` array with a change set and a cached list simulates a delta-only push; the regular observable hook rebuilds the list before notifying the consumer.
- In full transfer mode a snapshot without a change set is exposed as all additions each time. If the spec sets `Globals.observableQueryTransferMode`, restore the original value in teardown.

## Query boundaries

Wrap the suspense hook consumer in `QueryBoundary`. Hold a snapshot request pending (or withhold a ready observable result) to assert `loadingFallback`.

- A snapshot result with exceptions produces `QueryFailed`; otherwise an unauthorized result produces `QueryUnauthorized`. Use these envelopes to exercise the boundary.
- An observable suspense resource ignores every `isReady: false` push. While pending, a ready result with exceptions or denied authorization reaches the boundary with the same precedence. Once the first ready, authorized result without exceptions renders, later failures do not replace it with an error fallback; assert that the last good view remains, and that a later successful push can update it. Test initial failure using a fresh resource.
- `fallback` renders for a caught error unless `onError(info)` is supplied. `onError` renders the error view and receives `error`, `isQueryFailed`, `isQueryUnauthorized` and `reset()`; a nullish return renders nothing.

## Messaging hooks

- `useOnMessage(MessageType, callback, filter?)` subscribes for the component's lifetime; `useSendMessage()` returns a publish function.
- `MessengerScope` creates a child messenger that receives its parent's messages. `trickleDownToChildren` (default true) passes messages on to nested scopes; `bubbleToParent` (default false) sends the scope's own messages up to the parent.
- To assert a sent message, provide a real `Messenger` through `ArcContext` and subscribe to it, or render inside a `MessengerScope` with `bubbleToParent`.

## Example

```tsx
// for_MaintenancePanel/when_scheduling_is_suspended.tsx
import React from 'react';
import { render, screen } from '@testing-library/react';
import { Availability, Suspended } from '@cratis/arc/availability';
import { AvailabilityContext } from '@cratis/arc.react/availability';
import { MaintenancePanel } from '../MaintenancePanel';

describe('when scheduling is suspended', () => {
    beforeEach(() => {
        render(
            <AvailabilityContext.Provider value={new Availability([
                { name: 'Maintenance.Planning.Schedule', module: 'Maintenance', feature: 'Planning', slice: 'Schedule', reason: Suspended }
            ])}>
                <MaintenancePanel />
            </AvailabilityContext.Provider>);
    });

    it('should explain that scheduling is paused', () => screen.getByText('Scheduling is paused').should.exist);
    it('should not offer scheduling', () => (screen.queryByRole('button', { name: 'Schedule' }) === null).should.be.true);
});
```

## Mounting a withViewModel component

Prefer a view-model spec. When you must mount, for example for keyboard handling:

- Render inside `MVVM` and a memory router. `MVVM` registers the root bindings (`INavigation`, `ILocalStorage`, `IIdentityProvider`, `IMessenger`) and configures MobX, and `withViewModel` reads route and query parameters.
- The view model is resolved from a child of the global `tsyringe` container. Register fakes for its own dependencies (such as the command proxy) with `container.registerInstance(ScheduleMaintenance, command)` before rendering, and call `container.reset()` after the spec.
- `withViewModel` registers `IDialogs`, `IMessenger`, `DialogContextContent`, `ICommandScope` and `IQueryScope` per component, so root registrations cannot replace them. Supply the messenger through `ArcContext` (`messenger`) and the dialog context through `DialogContext.Provider`.
- The registered `IDialogs` routes confirmations and busy indicators to `DialogComponentsContext`. Fake them there, for example `showConfirmation: sinon.stub().resolves([DialogResult.Yes, {}])`. Custom dialogs opened with `show(request)` need the real dialog component; spec those flows on the view model.
