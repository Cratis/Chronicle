<!-- cratis-ai-managed: skills/cratis-arc-diagnose-live-query/references/typescript.md -->
# Trace one subscription on a TypeScript server

## Compare the snapshot with the open stream

Use the failing caller's credentials and tenant on every probe. Names below are illustrative; use the deployed route and the query identifier from the generated proxy. For a query taking `depot`, start with:

```sh
route=http://localhost:3000/api/dispatch/runs
curl -i "$route?depot=north"
curl -i "$route?depot=north&waitForFirstResult=true&waitForFirstResultTimeout=5"
curl -X QUERY "$route" -H 'Content-Type: application/json' \
  -d '{"arguments":{"depot":"north"},"paging":{"page":0,"pageSize":10},"sorting":{"field":"id","direction":"asc"}}'
curl -N -H 'Accept: text/event-stream' "$route?depot=north" | tee capture.sse
```

Match paging and sorting across probes when the client uses them. `QUERY` accepts structured JSON arguments; if `generatedApis.enableQueryHttpMethod` is false, use GET. Without waiting, an allowed current `BehaviorSubject` value gives 200 (including `[]`); a plain `Subject` or buffered `ReplaySubject` has no readable current value and gives 202, `isReady: false`; a plain-HTTP 202 snapshot also carries `notReadyHint` (repeat with `waitForFirstResult=true`), which ready results, errors, SSE and WebSocket messages never carry. Waiting subscribes if needed: a replay can now satisfy the read. Timeout defaults to 30 seconds; supply a positive decimal up to 120. Distinguish 408 (no allowed value by deadline) from 500 (completed without a value). A `SnapshotStreamError` points to a snapshot declaration returning a stream: verify generated metadata or explicitly mark the static query `@query({ observable: true })`.

Keep SSE open across one matching write. Confirm storage, then watch whether the actual query source emits the new identity under this tenant. Compare the emitted list with the rendered, authorized result. Never substitute `[]` for a failed source. After capturing the second result, stop capture and run `node scripts/check-frames.mjs < capture.sse` from the skill directory. This checks successful direct SSE frames, not their identities.

## Distinguish upgrade, subscribe and delivery

The standalone Node host handles upgrades. In Express, mount `const middleware = cratisArc(arc)` from `@cratis/arc.express` with `app.use(middleware)`, then `const closeSockets = middleware.injectWebSocket(listener)` on the actual HTTP listener; `await closeSockets()` at shutdown. Express HTTP auth middleware does not run on upgrades: authenticate through Arc or a trusted native session lookup. Fastify's `await app.register(cratisArc, { arc })` enables sockets unless disabled; on Hono/Node use `serveCratisArc(app, arc, options)` with the Arc middleware mounted. Ensure the reverse proxy forwards upgrades and does not buffer SSE.

* **Direct WS:** upgrade `ws://localhost:3000/api/dispatch/runs?depot=north`; inspect `Data.data` (a query result), not just the successful upgrade.
* **WS hub:** upgrade `ws://localhost:3000/.cratis/queries/ws`. Wait for `Connected`, then send the first JSON frame below. Look for `QueryResult.payload` for `runs`, not a sibling or a `Ping`. After testing send the second frame.

```json
{"type":"Subscribe","queryId":"runs","revision":1,"payload":{"queryName":"Dispatch.Run.observe","arguments":{"depot":"north"},"transferMode":"delta"}}
```
```json
{"type":"Unsubscribe","queryId":"runs","revision":2}
```

Hub arguments are flat string/null values (null omitted); `page`, `pageSize`, `sortBy`, `sortDirection` belong beside `arguments`. When `Connected.supportsSubscriptionRevisions` is true use positive safe integers, increasing for replacements. Immediately replaying subscribe 1 after unsubscribe 2 must not restore it. Revisions are per connection and query ID; tombstones expire after two minutes and are capacity-bounded.

* **SSE hub:** `curl -N http://localhost:3000/.cratis/queries/sse`; take the connection ID from `Connected.payload`. POST JSON to `/.cratis/queries/sse/subscribe`, e.g. `{"connectionId":"<issued>","queryId":"runs","revision":1,"request":{"queryName":"Dispatch.Run.observe","arguments":{"depot":"north"}}}`. POST the same IDs and revision 2 without `request` to `/.cratis/queries/sse/unsubscribe`. Check both control response and stream. Wrong content type → 415; rejected origin → 403; unknown connection or wrong owner → 404. Match tenant and authenticated principal, or anonymous peer address; never share connection IDs. Reopen after an identity change.
* **Transfer:** `full` sends full data. For lists `delta` sends a full baseline then `changeSet` without `data`; omitted/unrecognized sends both list and changes. Match `added`, `replaced`, `removed` by a unique primitive case-insensitive `id` property per item; ambiguous/missing identities fall back to JSON comparison. Inspect full mode if ordering matters. Suppressed emissions do not advance the baseline.
* **Denial vs silence:** check validation, `isAuthorized`, exceptions and correlation ID even if the socket is open. A hub `Unauthorized` differs from transport `Error` and from a guard silently suppressing a candidate. Inspect scoped guards in `query.observableEmissionGuards` in registration order: `check(emission)` sees rendered `data`, `input`, `queryName`, `context`, `isFirstEmission` and `signal`. `ObservableEmissionDecision.Allow` permits delivery, `Suppress` skips it, `DenyAndTerminate` ends it; most restrictive wins, and a thrown guard fails closed. Inspect decisions without logging payloads or disabling policy.

## Health and limits

For example, `ArcApplication.createBuilder({ query: { enableObservableHealth: true, maxObservableHubConnectionsPerCaller: 8 } })` enables caller-scoped diagnostics and narrows one caller's physical connections. Health is off by default. GET `/.cratis/queries/health` as the same authenticated caller before subscribe, during delivery and after cancel: compare `totalConnections`, `totalSubscriptions`, `connections[].subscriptions` and `querySubscriptions` for this tenant/principal. Counts show hub registration. Each subscriber's `lastDataServedAt` records the last result frame the server sent (ping/pong timestamps are null in this SDK). Neither proves the browser received or rendered it.

Inspect the following `query` options against the failed stage before increasing a budget:

| Option(s) | Default and diagnostic use |
| --- | --- |
| `allowedOrigins` | Present Origin must match trusted scheme and authority by default; absent Origin is permitted, not authentication. An explicit list replaces same-origin policy, e.g. `['https://dispatch.example']`; alternatively use `(origin, request, native) => boolean` or async equivalent. Do not trust unverified forwarded headers. |
| `keepAliveIntervalMs` | 30000; 0 disables. Compare advertised interval and idle `Ping` with proxy timeout; successful writes reset the timer. |
| `maxObservableSubscriptions`, `maxObservableSubscriptionsPerCaller` | 4096 each; include subscriptions still opening. Anonymous peers behind one proxy can share a budget. |
| `maxObservableHubConnections`, `maxObservableHubConnectionsPerCaller` | 512 each; exhausted physical connection capacity can reject the opening with 503. |
| `maxObservableHubSubscriptionsPerConnection` | 256; a connected hub can still reject the next logical subscription. |
| `maxObservableInboundFrames`, `maxObservableOutboundFrames` | 256 each; distinguish a backlog of controls from a slow receiver. |
| `maxObservablePendingEmissions` | 256; check whether the producer outruns delivery. |
| `maxObservableInboundFrameBytes`, `maxObservableOutboundFrameBytes` | 65536 and 1048576; compare control/frame size and serialized result size respectively. Oversized inbound WS frames can close with 1009. |
| `maxObservableTombstones` | 1024; bounds retained canceled revisions. |
| `observableHandshakeTimeoutMs`, `observableShutdownTimeoutMs` | 10000 each; distinguish an upgrade deadline from the deadline for joining subscriptions during shutdown. |

## Browser-side evidence

In a React client, read the client's own view of its live queries before probing the server. The snapshot is tooling data; never render business state from it.

```tsx
import { useContext, useEffect, useState } from 'react';
import { ArcContext } from '@cratis/arc.react';
import { ObservableQueryDiagnosticsSnapshot } from '@cratis/arc/queries';

export const useLiveQueryDiagnostics = () => {
    const arc = useContext(ArcContext);
    const [snapshot, setSnapshot] = useState<ObservableQueryDiagnosticsSnapshot>();
    useEffect(() => {
        const diagnostics = arc.observableQueryDiagnostics;
        if (!diagnostics) return;
        setSnapshot(diagnostics.getSnapshot());
        const subscription = diagnostics.snapshots$.subscribe(setSnapshot);
        return () => subscription.unsubscribe();
    }, [arc.observableQueryDiagnostics]);
    return snapshot;
};
```

| Snapshot part | Read it for |
| --- | --- |
| `transport` | `queryTransportMethod` and `queryDirectMode` actually in effect. |
| `multiplexer` | `isConnected`, configured, effective and active connection counts, and per connection `isConnected` and `queryCount`. |
| `cache` | `healthy`, and per entry `key`, `queryName`, `subscriberCount`, `subscribed`, `hasResult`, `estimatedBytes`. |
| `ownership` | Owner label per cache key: one label per key, the last hook to register wins. A hook given no `owner` is tracked with an empty label, so the ownership maps count tracked query keys, not labelled components. Filter out empty labels, or pass `owner` to the hooks you want named. |
| `health` | `allQueriesConnected` is true only when at least one shared hub connection is connected and `cache.healthy` is true (every entry with mounted consumers has a registered live subscription). It is not per query and does not prove delivery. A mounted snapshot (`useQuery`) entry never registers a subscription, so it shows `subscribed: false` and keeps `cache.healthy` false. `disconnectedQueryCount` counts disconnected shared connections, not queries. |

- `snapshots$` does not replay and does not publish on every cache or connection change; call `getSnapshot()` for a fresh reading.
- Direct connections and polling are not part of `multiplexer`; read `health` together with `transport` and the cache entries.
- An observable entry with subscribers but `subscribed: false` or `hasResult: false` points at the subscribe or delivery stage above.
- **Correlate with the server.** Take the stuck entry's `queryName` and find the same `queryName` in the backend health feed's `querySubscriptions` (`/.cratis/queries/health`). `subscribed: true` only means a local teardown is registered, not that the server accepted the subscription. On the matching subscriber, `lastDataServedAt` is when the server last sent a result. A missing subscriber points at transport, authentication, query name or snapshot timing. An old or null `lastDataServedAt` points at the source, but an unchanged source may legitimately send nothing. Neither proves the browser received or rendered the result.

## Not supported in this SDK

* Global or role-configurable cross-caller query health: use caller-scoped health and separately authorized host metrics. Ping/pong timestamps in health are null; inspect actual hub traffic.
* A raw Fetch handler alone cannot perform a Node WebSocket upgrade: install the host bridge or compare direct SSE instead.
