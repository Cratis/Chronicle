---
name: cratis-arc-react-bind-slice
description: Use when mounting the Arc React host, binding generated query or command proxies, coordinating Save/Discard with CommandScope, setting up single-language literals, or reading identity, availability or slice context (including SliceLocationPlugin). Not for Components tables or forms, Arc MVVM view-model classes, multilingual catalogs and switchers, or proxy generation.
compatibility: Requires react, react-dom, reflect-metadata, @cratis/arc, @cratis/arc.react and @cratis/fundamentals, plus proxies generated for React.
---
<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/SKILL.md -->

# Bind generated proxies in a React component

## Contents

- What it is
- When to use it
- How it behaves at runtime
- Default path
- Capability catalog
- Avoid
- Related skills

## What it is

Arc React binds screens to backend slices through **generated proxies**, one class per query or command in any backend language (`cratis-arc-generate-proxies` where installed). Each holds the route, argument and result types, client validation and typed hooks. Server part and slice location vary by SDK (see Generated metadata in your language reference). Never write `fetch`, a URL or a hand-made proxy in a screen.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. React screens use the typescript reference whatever the backend; the sections named below are there.

## When to use it

- Hand-written binding: a custom view, a live dashboard, a button command with known inputs, a page-level save bar.
- Prefer a Components surface when one fits: `cratis-components-display-list` for a query-backed table, `cratis-components-submit-form` for a form or dialog collecting command input. Never also call the hook for a query such a surface binds.
- For presentation logic or collaborators in a class, use `cratis-arc-react-separate-view-model` (where installed).

## How it behaves at runtime

- **One host**, mounted once, supplies request settings, the query cache, identity, the root messenger, a default command scope and slice context.
- **Two kinds of query.** A *snapshot* query is request/response and can be re-run; an *observable* query is a live subscription the server pushes to. The backend return type decides; collection queries add sorting and paging.
- **Shared, cached entries.** Hooks with the same query, arguments, page, page size and sort order share one cache entry. Observable hooks on it share one subscription. Snapshot hooks share only the last result: each mount sends its own request and `perform()` refreshes its own hook, so give shared snapshot data one owner and pass it down, or use an observable query (see Snapshot query in your language reference). A released entry is kept for the retention window (30 seconds unless configured); returning within it shows cached data at once while a snapshot query fetches again. Other arguments, page or sort use another entry, never the previous key's data.
- **Delta transfer.** By default a shared-hub subscription asks for an initial snapshot, then only changes, applied by the ordinary hook; direct mode and Polling are outside this. Changes need items with an `Id` property: the .NET backend sends a full snapshot on every change for a collection whose items have none, and for a sorted or paged collection when a change would reorder it.
- **Arguments are checked before sending.** If the query's client validator reports a finding, Arc returns a ready, invalid result without sending the query; any finding blocks, even one with `withSeverity` Warning or Information (only commands filter by allowed severity). A missing required argument is a separate skip: nothing is sent and an observable hook never subscribes, so gate it with `when`.
- **Commands are independent instances**, stable across renders, with the host's settings, change tracking against initial values, and registration in the nearest command scope. Expected failures come back as a failed result rather than an exception: a refusal, an unknown route, a network failure and an unreadable response. The last three have `hasExceptions` true and `isRetryable` false. Execution can still reject on an unexpected error (such as a throwing headers callback), so branch on the result and also keep a `catch`.
- **Reads catch up after writes.** Success means the write was accepted; the read model updates once the event is processed (no upper bound: never wait a fixed time) and an observable query pushes it. After a create, a record screen's ready result without data is pending, not missing (`cratis-platform-deliver-slice`). Nothing refreshes a snapshot query (neither the command nor a command scope): call its `perform()` after success; it may lag. Prefer an observable query for data the screen's own commands change.
- **Headers are read per request; caches keep the old caller.** Cached results, open live connections and the identity stay the previous caller's until you update the identity and reconnect (see Identity).

## Default path

0. Place the screen and mount it from the feature's composition page: structure (`references/typescript-structure.md`), routes (`references/typescript-navigation.md`).
1. Import the decorator-metadata polyfill first in the entry module, then mount the Arc host once; inside it, in order: Components provider, `DialogComponents`, MVVM provider, router.
2. In the component that shows data, call the generated query's ordinary hook on every render, with `when(condition)` while a required argument is unknown. Branch on the result in Result state order (see Query hooks in your language reference).
3. For an action whose inputs are known, call the generated command's hook, set values through its setter, execute, and classify the result in Command result order (see Commands in your language reference).
4. Let the query, not the command, update what is shown.

Accepted model (`cratis-screenplay-accept-model` where installed)? Follow [the React guide](references/react-screen-from-model.md).

## Capability catalog

### Host (Arc provider props)

| Prop | What it does and when to set it |
| --- | --- |
| `microservice` | Backend service the requests address, when an ingress routes by service. |
| `apiBasePath` | Prefix before every Arc request when served under a sub-path; never repeat the route's `/api`. |
| `origin` | Backend on another origin. |
| `locale` | UI language, sent as `Accept-Language` (details: `references/typescript-localization.md`). |
| `httpHeadersCallback` | Extra headers (tenant, bearer), read per request; never `Accept-Language`. Event streams and WebSockets carry none, so authenticate live queries with cookies, an `eventSourceFactory` or Polling (see Request configuration in your language reference). Keep the function stable. |
| `development` | Defers view-model disposal so StrictMode remounts keep their instance. |
| `detailsType` | Prefer the generated class whose decorated fields type the identity's application details. |
| `queryTransportMethod` | Server-sent events through a shared hub (default), WebSocket, or Polling (only when long-lived connections are cut or the backend scales to zero; it lags by the interval). |
| `queryConnectionCount` | Pooled hub connections (server-sent events cap at four). Raise only for a proven bottleneck. |
| `queryDirectMode` | Each observable query on its own route instead of the hub. Polling is always per query. |
| `observableQueryTransferMode` | Delta (default) or Full; global across nested hosts. Set before any subscription. |
| `queryCacheRetentionMs` | How long a released query entry and its subscription stay cached. Zero evicts immediately. |
| `eventSourceFactory` | Custom server-sent-events client where the global one is missing or needs credentials. |
| `sliceMarkers` | Off by default. Marks slice scopes and open `useDialog` content with `data-cratis-*` attributes for tooling. |
| `applicationContext` | A `new ApplicationContext()` created outside React; non-React code reads it with `subscribe` and `getSnapshot`. |

In the Arc context, `reconnectQueries()` clears ordinary and Suspense caches, closes shared live connections and reruns mounted queries with current credentials. For tooling, use `observableQueryDiagnostics` (`cratis-arc-diagnose-live-query` where installed). Nested hosts do not isolate transport, headers or identity. Route the live transport through proxies or gateways to the backend under the API prefix.

**Startup globals** (before rendering): Polling timing and the snapshot-query HTTP method; `Auto` can retry as GET, so use it only for URL-safe arguments. See Startup globals in your language reference.

### Query hooks (on each generated query)

| Hook | Generated on | Returns | Use when |
| --- | --- | --- | --- |
| `use(args?, sorting?)` | every query | snapshot: result, perform, setSorting. Observable collection: result, setSorting. Observable single item: result. | Default. |
| `useWithPaging(pageSize, args?, sorting?)` | collection queries | the `use` tuple plus setPage, setPageSize | The server pages the collection; never slice on the client. |
| `useSuspense(...)` | every query | same tuple as `use` | Suspend while loading and throw on failure, under a query boundary. |
| `useSuspenseWithPaging(pageSize, ...)` | collection queries | same tuple as `useWithPaging` | Paged and suspending. |
| `useChangeStream(args?, getKey?, sorting?)` | observable collection queries | a change set: added, replaced, removed | Sync an external collection (canvas, map layer). |
| `when(condition)` then any hook above except the change stream | every query | same tuples | Hold the query until a condition holds. |

- A query without parameters takes no `args` on its own hooks; through `when`, arguments always come first.
- **Proxy members:** `sortBy` (collection queries) has ascending and descending per model property, for initial sorting or `setSorting`. `part` and `sliceLocation`, where emitted, identify it for availability and slice context. `route`, `roles` and `defaultValue` describe it.
- **Paging:** `setPage` is zero-based. `result.paging` reports `page`, `size`, `totalItems` and `totalPages`.
- **`perform(args?, options?)`** re-runs a snapshot query (the hook's arguments when none are passed); `options.timeoutMs` is a deadline for that run, after which the result is ready, unsuccessful and has exceptions.
- **Raw hooks** (`useQuery`, `useObservableQuery`, their paging and suspense variants, `useChangeStream`) take the query class first; `useQuery` and `useQueryWithPaging` also accept `{ isEnabled, timeoutMs }`, for a hook-level deadline. There is no paged change stream.
- **Disabled (`when(false)`)**: the hook returns the empty default, ready, though nothing ran; a single-item default is an empty object, so check the condition before `hasData`. A called `perform` still runs. `when` is not authorization.
- **Suspense:** a failure throws `QueryFailed` (exceptions) or `QueryUnauthorized`; an invalid or unsuccessful result is returned, so check `isValid` and `isSuccess` first. A boundary reset replays a cached failure, so screens needing retry use the ordinary hooks. Suspense keeps its own caches (see Suspense in your language reference).
- **Suspense with observable collections** replaces `data` per emission without applying deltas, so in Delta mode an update can empty the list. Suspend only snapshot queries, single items, or a Full-mode host.
- **Change streams** hold the latest change set as state: the server's when it sends one (even first), otherwise a diff of successive results, where the first and every Full-mode result list all items as added. Diffs ignore order. `getKey` (stable primitive) lets a diff report replaced instead of removed plus added. Sync an external collection's membership with it, never announce domain events (see Change stream in your language reference).

### Query boundaries and scope

- **`QueryBoundary`**: Suspense plus error handling: `loadingFallback` while pending, `fallback` or `onError(info)` on failure; `info` has `error`, `isQueryFailed`, `isQueryUnauthorized` and `reset()`. Check `error` is a `QueryFailed` before reading `exceptionMessages`.
- **`QueryErrorBoundary`**: the error half alone, with the same `fallback` and `onError`, for an application's own Suspense boundary.
- **`QueryScope`** (`setIsPerforming`) and `useQueryScope()`: one busy flag for the non-suspending query hooks below; observable hooks count until their first result. A child scope does not fire the parent's callback, so put one indicator's queries under one scope.

### Result state

The result has `data` and flags. Check in this order; stop at the first that applies:

1. `isAuthorized` false: denied, explained by `authorizationFailureReason`; `isNotAvailable(result)` and `isSuspended(result)` separate an unoffered or paused part from a forbidden caller.
2. `isValid` false: arguments failed validation (`validationResults`).
3. `hasExceptions`: the server failed; `exceptionMessages` and `exceptionStackTrace` are diagnostics, not copy.
4. `isReady` false, or `isPerforming` without data: pending, never empty; an observable query awaiting its first result is pending, not failed.
5. `isSuccess` false: any other failure, qualified by `isRetryable` and `errorCode`.
6. `hasData` false (a collection with no items): show the empty state.
7. Otherwise render `data`. `isPerforming` with data means refreshing: keep it visible.

### Commands (on each generated command)

- **`use(initialValues?)`** returns the command, a values setter and a values clearer. Initial values become the draft and baseline once (key the editor by record identity). Use the setter in input handlers: it re-renders, while direct assignment re-renders only when `hasChanges` flips. The clearer unsets every property.
- **Instance:** `execute()` sends it; success makes the submitted values the baseline, so edits made during the request stay changes. `validate()` runs server authorization and validation without executing; `validateClientSide()` runs local rules only. `hasChanges`, `setInitialValues(values)`, `revertChanges()` and `clear()` manage the draft; `setInitialValuesFromCurrentValues()` deliberately accepts the current draft, never as a post-save step. `route`, `roles`, `part`, `sliceLocation` (where emitted) and `propertyDescriptors` describe it.
- **Severity override:** `execute(allowedSeverity, ignoreWarnings)` for "save anyway": execute allowing Information; when only warnings fail, confirm and execute allowing Warning. Generated and server blocking-severity policies cannot be relaxed this way.
- Use the hook. `new` a command only outside React or per overlapping gesture (instant feedback): process-wide settings, no host `locale`, no scope.
- **Required inputs:** an unset non-optional property fails client validation (reason `rule`, detail `Required`) and nothing is sent. The hook creates no identifiers.

### Command result

The result has flags, `validationResults`, a typed `response` (only on success) and chainable callbacks (full list: Commands in your language reference). Findings carry `severity`, `members` (property names), `reason` and `reasonDetail`. Choose copy by `reason`, never by message text; treat an unknown reason as `rule`.

Classify a refusal in this order: suspended, not available, unauthorized, missing handler, concurrency violation, retryable, validation by field, anything else. A `concurrencyViolation` with `reasonDetail` `ReadChanged` or `ReadIncomplete` is a guarded read that changed or could not be completed, whatever `isRetryable` says: nothing was written, so re-read, keep the draft and let the user resubmit explicitly. Always keep the user's input and clear any busy state.

### Command scope

`CommandScope` gathers the commands created below it into one save bar. Props: `setHasChanges`, `setIsPerforming`, and per-command callbacks for executions the scope runs: `onBeforeExecute`, `onSuccess`, `onFailed`, `onException`, `onUnauthorized`, `onValidationFailure`. `useCommandScope()` gives `hasChanges`, `isPerforming`, `hasValidationFailures`, `hasExceptions`, `validationFailures`, `exceptions`, `aggregatedValidationFailures`, `aggregatedExceptions`, `execute()` and `revertChanges()`.

`execute()` runs the scope's own changed commands in sequence; child scopes add only failures and exceptions to the aggregates. It is not a transaction (a failure neither stops nor rolls back the others; report partial saves) and refreshes no query. `revertChanges()` does not re-render inputs; reset each editor through its setter.

### Identity

`useIdentity()`: `id`, `name`, `roles`, `details` (typed through `detailsType` or a type argument; may be absent), `isSet`, `isLoading`, `isInRole(role)`, `refresh()`, `clearIdentity()`.

When credentials change, change them first, then `refresh()` the identity (sign-in, new roles) or `clearIdentity()` (sign-out; it only resets the local identity), then `reconnectQueries()` before caller-scoped data renders. Arc resets no state in components that stay mounted, but `RequireRole` unmounts its children and their state for `whileLoading` during `refresh()` and for `forbidden` after `clearIdentity()`, and `refresh()` reloads the page when a signed-in identity resolves to unset. See Sign-in, sign-out and account switch in your language reference.

`RequireRole` renders children for `roles` (any one) and/or an `allow(details, identity)` predicate (both must pass when given), with `whileLoading` and `forbidden` slots. It forbids anonymous callers, denies when details are missing or the predicate throws, and with no rule denies everyone. It only hides; the server still authorizes every request.

### Availability

Availability says, live, whether a part is offered to this tenant or user at all. Use it only when the backend serves it (see your language reference).

- Opt in with `<Arc availability>` (or an `AvailabilityProvider` below the host); without it everything is available, with it nothing is until the first decision.
- Gate a screen with `RequireAvailable` (`part`, optional `args`, slots `whileLoading`, `unavailable`, `suspended`), a control with `useIsAvailable(part, args?)` (not `isKnown` is pending), and navigation or menus with `useAvailableItems(items, partOf)` (keep both stable). `useAvailability()` gives the decision object.

A part is a generated proxy (class or instance) carrying its part, or a full server name. Arguments scope the question and grant nothing. Nest `RequireAvailable` outside `RequireRole`. It only hides; the server still refuses an unavailable or suspended part.

### Messaging, slice, application context and dialogs

- **Messaging:** `MessengerScope`, `useOnMessage`, `useSendMessage` and `useMessenger` pass typed notifications (scoping: `cratis-arc-react-separate-view-model` where installed).
- **Slice context:** `useSliceContext()` gives the module, feature and slice a component renders in. Generated hooks register their proxy's slice location when it has one; `Slice`, `withSliceLocation`, the Arc Vite slice-location plugin (from folders) and `useRegisterSliceLocation` declare it otherwise.
- **Application context:** `useApplicationContext()` tells shared chrome what the user is viewing; contribute the screen and values with `useContributeApplicationContext` or `ApplicationContextContributor`, since Arc does not track routes. See Slice and application context in your language reference.
- **Dialogs**, confirmations and busy indicators: `cratis-components-coordinate-feedback` (where installed).

## Avoid

- Calling a hook inside a condition or loop, or reading a disabled query's default as data.
- Closing a dialog by waiting for a list to grow, or inserting the new row by hand (edge case: instant feedback, `references/typescript-instant-feedback.md`).
- Sending a caller identifier from a form: the server takes the caller from the real identity.
- Setting the host's `basePath`: it configures nothing. Use `apiBasePath` and the router's basename.
- Editing generated proxies: change the backend, regenerate, type-check the client.

## Related skills

- Generate and find proxies: `cratis-arc-generate-proxies` (where installed).
- `cratis-arc-page-query` (where installed) for server-side paging and sorting.
- `cratis-arc-diagnose-live-query` (where installed) when an observable query stays pending or misses updates.
