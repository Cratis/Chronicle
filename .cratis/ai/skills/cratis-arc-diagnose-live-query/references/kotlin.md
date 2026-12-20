<!-- cratis-ai-managed: skills/cratis-arc-diagnose-live-query/references/kotlin.md -->
# Trace a Kotlin observable query

## Establish the source and the first result

Use the existing Spring Boot Arc host and its generated observable performer. Names below are illustrative. For a state-backed query the important detail is the **actual returned object**, not just its declared type:

```kotlin
@ReadModel
data class Delivery(val id: String) {
    companion object {
        @JvmStatic
        fun active(@FromServices board: DispatchBoard): Flow<List<Delivery>> = board.active
    }
}
```

For example, if `board.active` is a tenant-specific `StateFlow<List<Delivery>>`, a snapshot can read its current list, even an empty one. A cold `Flow` wrapping that same state is not itself a `StateFlow`. A JDK `Flow.Publisher` or an adapted RxJava source (requires `io.cratis:arc-rxjava3`) can also stream without exposing readable state. In the reader's scope, collect `board.active.take(2).collect { rows -> inspectIds(rows) }` while making one distinct matching write **after** seeing the baseline. A state flow conflates equal values: publish a new list, don't mutate the current list in place. Compare under the same caller, tenant, arguments and page throughout.

Set `Q` to the actual generated query URL. Supply the affected caller's credentials and tenant headers to each probe without recording them.

```sh
curl -i "$Q"
curl -i -G "$Q" -d waitForFirstResult=true -d waitForFirstResultTimeout=3
curl -i -X QUERY "$Q" -H 'Content-Type: application/json' \
  -d '{"arguments":{},"paging":{"page":0,"pageSize":25},"sorting":{"field":"id","direction":"ascending"}}'
curl -NsS -H 'Accept: text/event-stream' "$Q" | tee capture.sse
```

`200` with `isReady`, `isSuccess` and empty `data` is a delivered empty result; `202` without a current value does not predict later delivery. Waiting collects for an allowed first result; the shortest of the requested seconds, configured wait and request timeout wins, and expiry gives `408` with an error QueryResult, not an empty result. Structured QUERY takes only `arguments`, `paging`, `sorting`; check `cratis.arc.endpoints.enable-query-http-method` if it gets 405 (`Allow: GET`). SSE emits blank-line-delimited `data:` QueryResults. Capture through the write, then run `node scripts/check-frames.mjs < capture.sse` from the skill directory; inspect the identity as well as the count.

## Locate a transport or delivery failure

- **Direct WebSocket:** upgrade the same route (`ws`/`wss`) with the same arguments. Both direct and hub sockets need `org.springframework.boot:spring-boot-starter-websocket` or `org.springframework:spring-websocket` on the runtime classpath. Look for `Data` with a QueryResult in `data`; distinguish timestamped `Ping`/`Pong` from data. A browser 403 before the upgrade can be an origin mismatch, not a failed query.
- **WebSocket hub:** upgrade `/.cratis/queries/ws`. `Connected` is physical admission only. Send `{"type":"Subscribe","queryId":"d1","revision":1,"payload":{"queryName":"Dispatch.Delivery.Active","arguments":{},"transferMode":"full"}}` using the actual generated query name. Match `QueryResult`, `Error` or `Unauthorized` by `queryId` and revision. Send `{"type":"Unsubscribe","queryId":"d1","revision":2}`; siblings should stay open. With `supportsSubscriptionRevisions`, replaying revision 1 does not resurrect d1 while the host keeps the cancellation record (up to two minutes and 1024 cancelled IDs per connection); after that, it can. Use safe integer revisions.
- **SSE hub:** GET `/.cratis/queries/sse` as an event stream, keep it open, and take the connection ID from `Connected.payload`. POST JSON `{"connectionId":"<id>","queryId":"d1","revision":1,"request":{"queryName":"Dispatch.Delivery.Active","transferMode":"delta"}}` to `/.cratis/queries/sse/subscribe`; POST `{"connectionId":"<id>","queryId":"d1","revision":2}` to `/.cratis/queries/sse/unsubscribe` as the same owner. Results arrive on the stream, not the control response. Read `keepAliveIntervalMs` on `Connected`; idle heartbeats do not establish delivery.
- **Collection transfer:** `full` replaces the list; `delta` needs the first delivered full baseline before subsequent change sets. Without a preference expect both snapshot and change set (initially all added). Stable unique keys permit replacements. Missing, null or duplicate keys in explicit delta mode fall back to serialized JSON membership: edits become remove/add, duplicate multiplicity and order-only changes aren't conveyed. Compare in `full` before blaming storage.
- **Admission versus delivery:** check argument validation, tenant resolution and query authorization even if the anonymous hub handshake succeeded. Register a `GuardObservableQueryEmission` Spring bean to check each candidate; `guard(context)` returns `CompletionStage<ObservableQueryEmissionVerdict>`. For synchronous checks use e.g. `BlockingObservableQueryEmissionGuard { ctx -> policy.verdict(ctx.principal, ctx.tenantId, ctx.data) }`. `ALLOW` delivers unless another guard is more restrictive; `SUPPRESS` stays open and `isFirstEmission` remains true until delivery; `DENY_AND_TERMINATE` or a guard failure fails closed. Capture correlation ID and verdict, not row contents. An `Unauthorized` ends that subscription. Compare the rendered page, source completion, failure and collector cancellation before assuming a transport drop.
- **Health:** as an authorized operator, GET (or QUERY) `/.cratis/queries/health`. Compare `data.connections` and `data.querySubscriptions` before opening, after the write and after cancellation. Compare `lastDataServedAt` with ping/pong activity. This authenticated server snapshot can describe other callers; don't expose it to diagnose a single row.

## Spring transport settings

All keys below have prefix `cratis.arc.observable-queries.`. Inspect effective settings before changing limits.

| Key | Default and diagnostic use |
| --- | --- |
| `web-socket-enabled` | `true`; disabling removes socket routes, not SSE. |
| `allowed-origins` | Empty (same-origin); for a separate dev frontend add its exact origin, not a wildcard. |
| `wait-for-first-result-timeout` | `30s`; caps the HTTP snapshot wait. |
| `keep-alive-interval` | `30s`; compare idle ping interval to proxy timeout; zero disables heartbeats. |
| `connection-timeout` | `30m`; maximum SSE lifetime, zero disables this timeout. |
| `maximum-connections` | `1000`; check direct and hub streams together at opening. |
| `maximum-subscriptions-per-connection` | `100`; check logical subscriptions on the crowded hub. |
| `maximum-inbound-message-size` | `65536` bytes; compare with WebSocket text frame size. |
| `outbound-buffer-capacity` | `64` pending frames per connection; investigate a slow consumer after admission. |
| `overload-retry-after-seconds` | `5`; `Retry-After` on rejected WebSocket upgrades only; SSE and hub overload (503/429) use `cratis.arc.overload-retry-after-seconds`. |

## Not supported in this SDK

- Reactor `Flux` and `org.reactivestreams.Publisher` as generated query returns — adapt to Kotlin `Flow` or JDK `Flow.Publisher` instead.
- Delta encoding of list moves — request `full` when exact ordering matters.
- WebSocket routes without Spring WebSocket — use direct SSE or the SSE hub rather than retrying the upgrade.
