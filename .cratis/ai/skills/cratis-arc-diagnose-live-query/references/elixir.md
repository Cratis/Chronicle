<!-- cratis-ai-managed: skills/cratis-arc-diagnose-live-query/references/elixir.md -->
# Trace an observable query in Elixir

Supervise the module that uses `Cratis.Arc.Application` and serve `plug Cratis.Arc.Plug, application: Dispatch.Arc` on a Plug host that supports streaming and WebSocket upgrades. The query module must be discovered under `otp_app` or listed in `artifacts`. Names below are illustrative; use the route and query name from the affected client.

## Separate a read from a rerun

Replay the caller's credentials and tenant selection on each probe. With `route` set to the actual query URL, compare a snapshot, a structured read and a subscription:

```sh
curl "$route?depot=east"
curl -X QUERY -H 'Content-Type: application/json' -d '{"arguments":{"depot":"east"},"paging":{"page":0,"pageSize":10},"sorting":{"field":"id","direction":"asc"}}' "$route"
curl -N -H 'Accept: text/event-stream' "$route?depot=east" | tee capture.sse
```

Plain GET executes the query once; for the same page as the structured read append `&page=0&pageSize=10&sortBy=id&sortDirection=asc`. Direct SSE writes one query result per `data:` event. Wait for the first successful envelope before writing; after the write, compare the identity, not just the frame count. From the skill directory, `node scripts/check-frames.mjs < capture.sse` checks two successful ready frames, not their contents. A direct WebSocket upgrade on the query URL wraps each envelope in `{"type":"Data","data":…}`. It starts with empty arguments and options: use SSE or the hub to reproduce a parameterized query.

A temporary subscription process registers watches and topics, executes once, then runs the same pipeline with its captured context on notifications. For example, inside the read-model query module:

```elixir
observe :by_depot, params: [depot: :string], many: true, topics: ["runs"] do
  {:ok, Dispatch.Runs.list(depot, ctx)}
end

# After the matching write is visible:
# Cratis.Arc.Notifier.notify(Dispatch.Arc, "runs")
```

Check that the notification reaches the subscriber's node. For multiple nodes, broadcast and call `notify/2` locally on each. For `watch: [Dispatch.Run]`, check the Chronicle model and the client's namespace in the subscription context; for a custom `{watch_module, target}` check that `subscribe(target, ctx, pid)` succeeds. A first snapshot alone does not prove a watcher attached. Reruns coalesce notifications over 25 ms; don't expect one result per write. Connection loss ends the subscription; reconnect and subscribe again, including after changing caller or tenant.

## Inspect hub controls and deliveries

Upgrade `/.cratis/queries/ws`. `Connected.payload` identifies the connection, not a subscription. Send these text messages separately, with the matching write between them:

```json
{"type":"Subscribe","queryId":"east","revision":1,"payload":{"queryName":"Dispatch.Runs.ByDepot","arguments":{"depot":"east"},"transferMode":"delta"}}
```
```json
{"type":"Unsubscribe","queryId":"east","revision":2}
```

On SSE open `/.cratis/queries/sse`, then POST JSON to its `/subscribe` with `{"connectionId":"<Connected.payload>","queryId":"east","revision":1,"request":{"queryName":"Dispatch.Runs.ByDepot","arguments":{"depot":"east"},"transferMode":"delta"}}`. POST to `/unsubscribe` with the same IDs, revision 2 and no request. Authenticate stream and controls; the registry checks principal ID and authenticated status, and subscription uses the control request's context. Route controls to the stream's node. A 404 means unknown connection or different owner; 400 means malformed control; 503 means the control wasn't acknowledged within five seconds. A 200 is not a query result: inspect the stream.

- When `supportsSubscriptionRevisions` is true, use increasing positive safe integers per query ID. Replaying revision 1 after cancellation at 2 on the same connection should not restart it. Revisions are optional, but unversioned controls don't provide that ordering.
- Match `QueryResult.payload` by `queryId` and revision. `Error` can mean an unknown query name. Opening authentication failure differs from an unauthorized query result: `authorized? == false` emits `Unauthorized` and stops that hub subscription, not its siblings. Inspect validation and failure fields on other results; keep the correlation ID, not the credentials.
- `full` returns snapshots. For successful collections, omitted mode returns `data` plus `changeSet`; `delta` starts with `data`. Later unordered, unpaged results with IDs send only `changeSet` (`added`, `replaced`, `removed` contain items). Use unique stable IDs; Arc recognizes `id` case-insensitively. Without identifiable items, delta retains `data` alongside value-based changes. With `sortBy` or nonzero `pageSize`, delta keeps the snapshot instead. Compare hub request `page`, `pageSize`, `sortBy`, `sortDirection` with the client before diagnosing a missing row.
- `keepAliveIntervalMs` advertises 10000. An idle SSE hub emits `Ping`; WebSocket responds to a client `Ping` with `Pong`. Neither proves a query reran.

## Not supported in this SDK

- `waitForFirstResult` and `waitForFirstResultTimeout` are reserved on snapshot GET, not a wait mechanism. Bound a direct SSE observation on the client instead; for the non-streaming fallback, space repeated plain GETs, each of which executes the query once.
- No separate per-emission suppression/denial guard API. Inspect authorization and filters in the ordinary query pipeline on each rerun; never disable them for a probe.
- No query health feed. Correlate a direct SSE capture, hub controls and the affected caller's result instead.
- No Arc hub settings for heartbeat interval, origin allowlists, per-caller subscription quotas or frame/queue budgets. Inspect the host and ingress origin policy, upgrade forwarding, resource limits, buffering and idle timeouts rather than copying another SDK's options.
