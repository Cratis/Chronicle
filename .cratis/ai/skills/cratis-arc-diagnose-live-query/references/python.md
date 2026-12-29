<!-- cratis-ai-managed: skills/cratis-arc-diagnose-live-query/references/python.md -->
# Python: diagnose a live query

A query is observable when its return annotation is `Observable[T]` or it is an async generator. Sources: `ObservableSubject(initial)` (`next(value)`, `complete()`, `on_close(callback)`; `identity_key=` names the item key), `observe(factory)` for an async generator function called once per subscriber, a subclass of `Observable`, and `Collection.observe()` from MongoDB.

Probe in this order, stopping at the first failure:

1. `GET <route>` returns a snapshot: `200`, or `202` with `isReady: false` when the stream has no value yet. Add `?waitForFirstResult=true&waitForFirstResultTimeout=5` to wait (`408` on timeout, `500` if the stream completes empty).
2. `GET <route>` with `Accept: text/event-stream` emits one `data:` frame per emission; a WebSocket upgrade on the route emits `Data` messages.
3. The hubs `/.cratis/queries/ws` and `/.cratis/queries/sse` carry many subscriptions: `Subscribe` names the query by its fully qualified name (`Library.Books.Book.ObserveAll`) and a `transferMode` of `full`, `delta` or the default (snapshot plus `changeSet`). A denied subscription gets `Unauthorized` for its `queryId` while the others continue. An incoming WebSocket text message over 64 KiB closes the connection with code `1009`; this receive limit does not cap outgoing query results.
4. `/.cratis/queries/health` lists live connections and subscriptions; outside Development it requires an authenticated caller.

Common causes: the data was changed without calling `next`; the subject is per process, so with several workers or replicas nothing reaches other processes (observe MongoDB instead); MongoDB is not a replica set (no change streams); items carry no `id`, so only snapshots are sent; a slow subscriber receives the latest value, not every value. Observable queries over Chronicle read models are not available: the client cannot watch a read model, so observe the MongoDB collection Chronicle projects into.
