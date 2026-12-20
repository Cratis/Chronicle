---
name: cratis-arc-diagnose-live-query
description: Use when an existing observable Arc query stays pending, misses a later update, disconnects or cannot stream through a proxy or client. For declaring a live source or changing its behavior, use cratis-arc-expose-query instead.
compatibility: Requires a running Arc host and access to the affected caller's read model and query.
---
<!-- cratis-ai-managed: skills/cratis-arc-diagnose-live-query/SKILL.md -->

# Find the first missing live update

A snapshot tests what the query can return now. A subscription tests whether the same caller receives a later change without asking again. A fresh snapshot after reconnecting can be correct even when live delivery is broken.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Default path: trace one write on one open subscription

1. Record the query identifier, route, arguments, filter, page, ordering, tenant and caller from the failing client. Keep credentials out of captures. Use a matching test record with a known identity (names such as delivery run are illustrative).
2. Open the query route as that caller with `Accept: text/event-stream`; use a non-buffering client. Keep the application's subscription open alongside it. Record the first successful ready result, even if empty. If it never arrives, check the source's initial value, query admission and first-emission guard before testing later delivery.
3. Make one permitted matching write and confirm success. Look up its identity in the **reader's** tenant, database and collection. If missing, investigate the writer or the Chronicle projection that owns the read model; a successful command is not proof that projection has caught up.
4. If the row exists, watch the storage notification and the query source separately under the same scope. Start both probes before repeating with a fresh identity. Check the watcher, predicate and publication before the transport. MongoDB change streams require a replica set or sharded cluster; process-local notifications need an explicit path from a writer on another node. A clock crossing midnight is not a storage write.
5. Compare the source value with the direct SSE result. If only the source changed, inspect row restrictions, rendering, sorting/paging and per-emission decisions as the affected caller. Do not bypass access controls to make a test pass.
6. If direct SSE carries the identity, trace the application's hub subscribe and matching data frame. If that frame contains the update, inspect client subscription arguments, transfer mode, delta application and generated query identifier before touching storage. After a caller or tenant switch, deliberately start a **new** subscription under the new scope.
   If the client's `queryTransportMethod` is Polling, there is no hub: trace its repeated GETs on the query route instead. It waits an interval between reads, backs off after not-ready (202), timeout (408) and server or network errors, delivers only results that changed and stops after an authorization or validation failure until a new subscription. A late row can be interval or backoff lag rather than a lost update (settings in `cratis-arc-react-bind-slice`).

## Diagnostic capability catalog

| Probe or control | What it tells you and when to use it |
| --- | --- |
| Snapshot GET | Read once on the query route. Inspect `isReady` and `isSuccess` separately from `data`: a ready empty list differs from no current value. Do not infer later delivery from 200 or a dead source from 202. |
| Structured QUERY | Where enabled, reproduce a read with the client's structured arguments, paging and sorting rather than translating a complex request into URL parameters. |
| Wait for first result | Where supported, `waitForFirstResult=true` tests whether an allowed result arrives on a single request; `waitForFirstResultTimeout` bounds the wait in seconds. It is not wait-for-change: a source that already holds a current value can answer at once, so it never proves a later update arrives. A timeout alone cannot distinguish silence from suppression. |
| Repeated snapshots | The non-streaming fallback when a buffering proxy or a client without streaming blocks SSE and WebSockets: repeat snapshot reads (with a first-result wait where supported) for a bounded number of attempts, with a delay that backs off after not-ready, timeout and errors, never in a tight loop. Each read reruns the whole query pipeline (admission, source, rendering, paging and emission checks), so polling a hot query costs real load. Changes between reads coalesce: polling shows the latest state, not that every update was delivered. Stop at an authorization or validation failure. |
| Direct SSE | A GET accepting `text/event-stream` tests one query without the hub. Read complete `data:` events, not arbitrary network chunks. |
| Direct WebSocket | Upgrade the query route to compare socket delivery with direct SSE; capture the handshake separately from the first query result. |
| WebSocket hub | At `/.cratis/queries/ws`, distinguish an admitted physical connection from a successful `Subscribe` for the intended `queryId` and query name. `Unsubscribe` removes that subscription, not its siblings. |
| SSE hub | Open `/.cratis/queries/sse`; POST to its `/subscribe` and `/unsubscribe` controls with the issued connection ID and matching ownership credentials. A silent open stream without a subscribe is expected. |
| Revisions | When the hub advertises subscription revisions, correlate controls and results by connection, query ID and revision. Most hosts block a subscribe at or below the latest revision held for that connection and query ID; Elixir blocks only a lower one, so replaying the cancelling revision reopens the subscription. A blocked subscribe is usually dropped silently but can instead get an `Error`, such as a subscription-limit error. Blocking lasts only while the host keeps the record: some hosts drop a cancelled record after a limited time or count, and then a delayed old subscribe is accepted again. |
| Transfer mode | Inspect `transferMode`: full results replace state; delta collection delivery needs an initial baseline before later change sets. Check stable item identities before treating remove/add as a missed update. With no preference, inspect the actual result rather than assuming delta-only frames. |
| Admission and delivery errors | Check authentication, authorization, origin and argument validation at opening. After admission distinguish a suppressed candidate (no delivery), terminal denial and source failure from an allowed empty value. Preserve the result and correlation ID without logging credentials. |
| Keep-alive | Inspect the advertised interval and idle `Ping` traffic; a ping is not query data. Compare idle disconnect timing with proxy timeouts. |
| Access and capacity | Compare configured origins, upgrade support, timeouts, connections, subscriptions, openings, message sizes and queue budgets with the failed operation. A rejected opening differs from a slow consumer losing an established stream. Use the host-specific settings in the language reference. |
| Query health | Where exposed, inspect `/.cratis/queries/health` to compare server-tracked subscriptions or aggregate counts before and after subscribe/cancel. Check scope and access first: telemetry may identify other callers. Absence from the feed is not proof a direct query failed; health never proves row delivery. |
| Client diagnostics snapshot | In a browser client that offers it, read the client's own view of its live queries (transport configuration, shared-connection state, cached subscriptions and their owners) before probing the server. It shows local subscription state, not delivery: direct connections and polling are outside the shared-connection summary. Match an entry's query name to the same name in the backend query health feed to compare local subscription state with the server's last data sent. Tooling data only; the TypeScript reference has the API. |
| Captured frame check | From the skill directory, run `node scripts/check-frames.mjs < capture.sse` on **direct SSE** with Node.js. It skips not-ready results, succeeds at two successful frames, and fails on malformed JSON, unsuccessful results or premature EOF. Match the test identity yourself. |

Use `cratis-arc-expose-query` if the source never re-emits, `cratis-arc-authorize-request` for an admission failure and `cratis-arc-generate-proxies` for a mismatched client identifier.
