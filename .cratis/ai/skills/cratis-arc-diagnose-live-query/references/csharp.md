<!-- cratis-ai-managed: skills/cratis-arc-diagnose-live-query/references/csharp.md -->
# C#: trace a missing delivery run on one subscription

## Contents

- Establish the baseline
- Find the first missing identity
- When the source is EF Core
- Compare the hub subscription
- Distinguish idle, overload and access failures

## Establish the baseline

Use the application's ASP.NET Core Arc host (`builder.AddCratisArc()`); for sockets put `app.UseWebSockets()` before `app.UseCratisArc()`. Use the generated proxy's route for HTTP probes. For hub controls use the query name the server registered (see below); the proxy's `queryName` is only a starting point, and neither is inferred from the URL. Names below are illustrative. Use a test caller, authorized tenant and non-sensitive data; keep real credentials out of transcripts.

Set `route` to the absolute query URL without query parameters. Configure curl with the same credentials and tenant selection as the caller. A snapshot and a subscription are different requests:

```sh
curl -i "$route?depot=North"
curl -i "$route?depot=North&waitForFirstResult=true&waitForFirstResultTimeout=10"
curl -sS -N -H 'Accept: text/event-stream' "$route?depot=North" | tee capture.sse
```

For a subject, the first GET reads its current `Value` if available (e.g. `BehaviorSubject<T>`); a ready, successful empty list is a baseline. Without a readable value (including MongoDB `Observe()`), expect 202, not an empty list. A suppressed current value can also give 202. Waiting subscribes for the first allowed value (positive timeout in seconds, default 30); 408 means none before timeout, 403 means terminal denial, and source failure or completion before a value can give 500. Repeated waits start new executions; they cannot prove a later emission on the original subscription. A plain HTTP read of a model-bound query returning `IAsyncEnumerable<T>` gives 400 with only a `message` body (it requires a streaming connection), not a QueryResult: this is not an argument or validation failure, so probe it with `Accept: text/event-stream` or a WebSocket. A controller action returning `IAsyncEnumerable<T>` instead collects allowed items until completion and answers with the bare array on success; the subject wait timeout does not bound that enumeration.

The transport is chosen per request: a WebSocket upgrade wins, otherwise an `Accept` header containing `text/event-stream` selects SSE, otherwise it is a plain HTTP read.

To reproduce a generated query's structured read, match the failing request, including its zero-based page and sort. `GeneratedApis.EnableQueryHttpMethod` is on by default; when disabled, use GET.

```sh
curl -i -X QUERY "$route" -H 'Content-Type: application/json' \
  -d '{"arguments":{"depot":"North"},"paging":{"page":0,"pageSize":20},"sorting":{"field":"departure","direction":"asc"}}'
```

## Find the first missing identity

1. Keep direct SSE open after the first ready result. Submit a matching delivery run through the normal command path; check command success and retain its ID. Ensure its sort position falls on the observed page.
2. Check the **reader's** resolved tenant database and collection. For example in `mongosh`, use `db.deliveryRuns.findOne({_id: runId})` with the actual BSON identity. If absent, trace persistence or projection catch-up before debugging HTTP.
3. If present, start `db.deliveryRuns.watch().next()` on that collection **before** a fresh write. Match `documentKey._id`; change streams require a replica set or sharded cluster. Separately observe the server source for the same arguments. A matching change but no updated source value points to the watcher, the predicate or a one-time materialization instead of `collection.Observe(...)`. A date boundary alone does not cause a database notification.
4. If the source emits, check caller restrictions and `IGuardObservableQueryEmission.Guard(context)`: `Allow` delivers, `Suppress` skips this candidate, `DenyAndTerminate` ends delivery as a denial, `Unavailable` ends it as a temporary failure of the check (see the last section). With several guards the caller sees one combined verdict: `DenyAndTerminate` overrides `Unavailable`, which overrides `Suppress`, which overrides `Allow`, so check every registered guard, not only the one you suspect. A throwing guard fails closed as a denial. Distinguish this from a query rejected at opening (arguments, authentication or authorization). Record correlation ID and outcome, not credentials. After an identity/tenant change, establish a fresh subscription.
5. Inspect whole SSE `data:` events, not individual chunks. From the skill directory run `node scripts/check-frames.mjs < capture.sse` after stopping capture. It skips not-ready events and requires two successful frames; independently confirm the second contains the test ID. If direct SSE works, follow the actual hub frames before changing the source. For a direct socket comparison, open the same query URL and arguments with `wss:` (or `ws:` for HTTP) using a WebSocket client with the same scope; verify both upgrade and a later result.

## When the source is EF Core

An EF Core `Observe()` source re-queries when it is notified; it has no change stream to watch, and nothing polls in place of a missing notifier. Match the symptom before changing the query:

| Symptom | Cause | Check |
| --- | --- | --- |
| A write from another process, or raw or bulk SQL, never arrives | Only `SaveChanges` on a context with Arc's interceptor is seen in process. Everything else needs the provider's notifier: `LISTEN/NOTIFY` on PostgreSQL, `SqlDependency` on SQL Server, none on SQLite. | The log for a notifier that failed to start (observation then continues in-process only), the PostgreSQL trigger, SQL Server Service Broker and its query-notification permissions. |
| Intermediate states are missing | A notification re-runs the query and emits the current result. It is not a change log. | Expected. Model the states as data if every one matters. |
| Callbacks, connections or listeners remain after clients leave or the host stops | A disconnect disposes that client's subscription only. Only completing the subject releases the observation. | Who owns the subject and where it is completed; see `cratis-arc-expose-query`. |
| Every client loses the stream when one leaves | The shared subject was completed on a single disconnect. | Complete it only when the observation itself ends. |
| A change to an included relationship does not refresh | The observation follows the root table. | Observe the related set too and re-evaluate on either. |

## Compare the hub subscription

Open `/.cratis/queries/ws` by WebSocket. `Connected.payload` is the physical connection ID, **not** a subscription. For a revision-capable connection (`supportsSubscriptionRevisions`), a pair of client controls looks like this. Set `queryName` to the exact name the server registered for the query, never the HTTP route. For a model-bound query this is usually the read model's full type name (namespace included), then `.` and the method name; generated query metadata can register a different name. For a controller action it is the full type name of the concrete controller that serves the action, then `.` and the method name. The generated proxy's `queryName` usually matches, but not always. For an action inherited from a base controller, the proxy uses the base class name: that name never selects the derived controller's action, and selects the base controller's own action only if that is registered separately. Use the concrete controller's name instead:

```json
{"type":"Subscribe","queryId":"trace","revision":1,"payload":{"queryName":"Dispatch.DeliveryRuns.Open","arguments":{"depot":"North"},"page":0,"pageSize":20,"sortBy":"departure","sortDirection":"asc","transferMode":"delta"}}
```

Inspect `QueryResult.payload` on `trace` and revision 1. `Error` or `Unauthorized` is not an empty successful result. When finished send `{"type":"Unsubscribe","queryId":"trace","revision":1}`, using the revision you subscribed with. The server ignores a lower unsubscribe revision and accepts an equal or higher one; a higher one also cancels the older work. A subscribe is ignored when its revision is at or below the latest revision the connection still holds for that query ID. A newer active subscription keeps blocking older controls. After an unsubscribe, the connection keeps that record for two minutes, and keeps at most 1,024 such records (the oldest go first); this is an ordering window for delayed controls, not a way to resume a subscription. Once it is dropped and nothing newer has replaced it, a delayed subscribe with an old revision is accepted again. To change arguments, subscribe again on the same `queryId` with a higher revision; it replaces the older subscription. Discard `QueryResult`, `Error`, `Unauthorized` and `Unavailable` frames whose revision is not current; `Connected`, `Ping` and `Pong` carry no revision, so keep them. After reconnecting, compare connection as well as query ID and revision.

For SSE hub, keep `GET /.cratis/queries/sse` open. Use the same owner credentials for both controls. Example POST bodies (`application/json`), substituting `Connected.payload` for `issued-id`:

- `/.cratis/queries/sse/subscribe`: `{"connectionId":"issued-id","queryId":"trace","revision":1,"request":{"queryName":"Dispatch.DeliveryRuns.Open","arguments":{"depot":"North"}}}`. Read results on the **open stream**, not the POST response.
- `/.cratis/queries/sse/unsubscribe`: `{"connectionId":"issued-id","queryId":"trace","revision":1}`. Siblings remain subscribed. Invalid control fields can give 400; a missing or unowned connection gives 404.

On hub subject collections, `full` sends snapshots only; omitted mode sends snapshots plus change sets when identity supports them. `delta` starts with a full baseline, then can send only `changeSet`. Look for a stable case-insensitive `Id` property; without identity the server sends data instead. An ordered delta that would not reproduce the new order also falls back to a snapshot. Replace state on a snapshot; don't apply patches against a previous connection's baseline. Async enumerable streams do not use `transferMode`.

## Distinguish idle, overload and access failures

Check these host settings under `Cratis:Arc` against what actually happened:

- `Query:KeepAliveInterval` defaults to 30 seconds; zero or negative disables it. Compare `Connected.keepAliveIntervalMs`, idle `Ping` frames and proxy timeouts. Ordinary traffic postpones idle pings; ping is not a result.
- `Query:AllowedWebSocketOrigins`: unset allows all; an empty array allows only same-origin browsers; listed origins extend same-origin, and `*` allows any. Clients without `Origin` pass this check: command-line success doesn't establish browser access. Origin admission is not authorization.
  - Once the setting exists, a WebSocket connection is accepted when it has no `Origin`, when its `Origin` equals the request's own scheme, host and port (from the `Host` header and the connection scheme as ASP.NET Core sees them), or when its `Origin` is listed. Anything else gets 403 on the upgrade, before any query runs, and a Warning log `Refused WebSocket connection to {path} from origin '...'`.
  - Behind a proxy that terminates TLS or rewrites `Host`, apply ASP.NET Core forwarded headers from the trusted proxy, or list the public origin.
  - Loopback gets no exception: a dev server on another port, or a dev proxy that rewrites `Host` (Vite `changeOrigin: true`), needs its origin listed in Development-only configuration.
  - CORS does not govern WebSocket connections.
  - To verify, expect `101 Switching Protocols` on `/.cratis/queries/ws` from each intended origin, and 403 plus that warning from an unlisted one.
- `Query:MaxQueuedEmissionsPerSubscription` defaults to 256 (minimum 1), including the in-flight emission. Overflow terminates that hub subscription or closes a direct connection. Compare source rate to consumer throughput before increasing it; reconnect for a fresh baseline.
- `QueryHealth:RequireAuthentication` defaults to authenticated outside Development and anonymous access in Development. `QueryHealth:Roles`, e.g. `"Operations,Support"`, requires authentication and any one configured role. Restrict the feed: it shows other subscriptions, not just the requesting caller's.

As a permitted operator, `curl -sS "$origin/.cratis/queries/health"` before and after subscribing/cancelling. `Cratis.Arc.Queries.QueryHealth.ObserveHealth` exposes `connections`, `totalConnections`, `totalSubscriptions` and `querySubscriptions` grouped by query identifier. Match the subscriber, protocol and `lastDataServedAt`; counts alone do not prove the row arrived.

An `Unavailable` verdict reports a check that temporarily could not complete, not a denial. The transport reports the combined verdict of all guards for that emission: a caller sees the temporary failure only when at least one guard returns `Unavailable` and none returns `DenyAndTerminate` or fails. No data is sent and that delivery ends. How it shows depends on the transport:

| Probe | Temporary guard failure | Denial |
| --- | --- | --- |
| Plain HTTP read of the observable query | 503 with `Retry-After: 1` and `isRetryable: true` | 403 |
| Hub connection opened with `supportsUnavailable=true`, subscribe sent with a revision | `Unavailable` frame for that `queryId` and revision | `Unauthorized` frame |
| Hub without that opt-in, or a subscribe without a revision | `Unauthorized` frame | `Unauthorized` frame |
| Direct WebSocket or SSE on the query route | final result with `isAuthorized: false`, then the stream ends | the same |

- Opt in on the request that opens the connection: add `supportsUnavailable=true` to the `/.cratis/queries/ws` upgrade URL or to `GET /.cratis/queries/sse`. `Connected.supportsUnavailable` is true only on a connection that opted in; a subscribe POST cannot opt in.
- To tell the two apart for a caller that sees `Unauthorized`, reproduce the failing emission as that caller on an opted-in hub connection with a revisioned subscribe. A subscription keeps the subscription scope it captured when it was established, and a fresh one can capture a different scope from identical arguments, so first recreate the original subscription's scope and the conditions its guards depend on, then trigger the same kind of change. A replay that succeeds under different conditions does not classify the original failure. Do this before changing permissions.
- A plain HTTP read classifies only a candidate it actually evaluates. Without `waitForFirstResult=true`, a source with no readable current value answers 202 and no guard runs. With it, the read evaluates later emissions until one produces an answer or the first-result deadline passes (408). A model-bound async enumerable answers 400. A successful first result says nothing about a later emission that is rejected, so do not use it to clear a subscription that fails after its baseline.
- Both are retryable, in different ways. After a hub `Unavailable` frame, back off, then subscribe again on the same `queryId` with a higher revision; sibling subscriptions keep streaming. After this 503, repeat the same HTTP read once the `Retry-After` time has passed. The Arc TypeScript client opts in on hub connections and retries by itself for hub subscriptions and for polling; a one-shot read returns its result and the caller decides whether to repeat it. A bare 503 status proves neither a guard failure nor a retryable one: an application exception mapping can also answer 503. Treat it as this temporary failure only when the body has `isRetryable: true` and the response carries `Retry-After`.
- A guard that throws a non-fatal exception, or cannot be constructed, counts as a denial on every transport, and the server logs it at Error. An explicit `Unavailable` verdict is not logged as an error. Cancellation is the exception: when the subscription or request token is already cancelled, an `OperationCanceledException` from the guard, or an `ObjectDisposedException` while the guard is being resolved, writes no guard-failure log. Any other non-fatal exception is still logged at Error. A plain HTTP read that reaches its first-result deadline answers 408, not 403. Guards apply to every observable query, so one guard with an unresolvable constructor dependency denies them all.

**Not supported in this SDK:** `QueryOptions` has no per-owner connection quota, maximum inbound frame size or handshake timeout setting. Inspect the ASP.NET Core host and proxy limits instead. There is no plain HTTP snapshot of a model-bound async enumerable (400) and no subject-style bounded first-result wait for any async enumerable; open SSE or a WebSocket and cancel the probe explicitly.
