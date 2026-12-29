<!-- cratis-ai-managed: skills/cratis-arc-expose-query/references/csharp-observable.md -->
# Observable queries in C#


## Observable sources

An observable query returns `ISubject<T>` or `ISubject<IEnumerable<T>>`. Prefer a provider source: it emits the current result, re-emits on change, and on MongoDB stops watching when the subscriber leaves. An EF Core observation needs an owned lifetime (below).

| Source | Emits | Notes |
| --- | --- | --- |
| `IMongoCollection<T>.Observe()` | The collection | Applies the request's paging and sorting and maintains the total count |
| `.Observe(filter)` | Matching documents | Filter is a lambda or a `FilterDefinition<T>` |
| `.Observe(filter, ignoreQueryContext: true)` | Matching documents, unpaged | For a supporting collection in a combined query, so only one source owns paging |
| `.ObserveSingle(filter)` | The first matching document | Never paged or sorted |
| `.ObserveById<T, TId>(id)` | The document with that `_id` | Never paged or sorted |
| `DbSet<T>.Observe(filter?, configure?)` | Matching entities | EF Core; applies paging and sorting |
| `DbSet<T>.ObserveSingle(filter?, configure?)` / `.ObserveById(id)` | One entity | EF Core |
| `IReadModels.Observe<T>(filter?)` | Every stored instance of a Chronicle read model | See the next section |
| A subject the application owns | Whatever it publishes | The producer owns paging, initial value and teardown |

`Observe` and `ObserveSingle` on MongoDB also accept a non-generic `FindOptions` for settings such as a timeout. `FindById` and `FindByIdAsync` are the one-shot counterparts.

MongoDB observation needs change streams: a replica set or sharded cluster. A standalone server fails with `MongoDBChangeStreamsNotSupported`. With the EF integration (`arc.WithEntityFrameworkCore()`), use `db.Permits.Observe(p => p.Zone == zone)`; its collection overload also accepts `ignoreQueryContext: true`. For an independently configured EF context, register `services.AddEntityFrameworkCoreObservation()` and call `options.AddObservation(serviceProvider)` on its options builder. EF Core observation refreshes on `SaveChanges` through an Arc-registered context, plus `LISTEN/NOTIFY` on PostgreSQL and `SqlDependency` on SQL Server; SQLite sees only in-process writes.

**An EF Core observation outlives its subscribers.** The subject owns change callbacks and a database notifier, and only completing the subject releases them. This differs from MongoDB observation, whose subject follows subscriber disposal.

- A client disconnect disposes that client's subscription only. Arc never completes the EF subject, so a query method that returns `db.Permits.Observe(...)` directly keeps its callbacks and notifier after the client has gone. A plain GET snapshot, also with `waitForFirstResult=true`, changes nothing about that.
- Default: give the observation an application-owned producer lifetime. A component the application owns creates the subject, keeps it, hands it to the query method and calls `OnCompleted()` on it when the observation is finished, at the latest on shutdown. Disposing an Rx subscription does not stop the observation.
- Never complete a shared subject because one client left: that ends the stream for every other client.
- Completion starts the cleanup; it does not wait for the notifier to be disposed. A later query failure reaches subscribers through `OnError` and ends the observation too.
- Test a disconnect, several concurrent clients and shutdown before releasing the query.

**A notification triggers a re-query; it is not a change log.** Each one re-runs the query and emits the current result, so intermediate states can be skipped, and a subscriber that joins later gets the current result, never the history. Nothing polls in place of a missing notifier. A write that bypasses `SaveChanges` on a context with Arc's interceptor (raw or bulk SQL, another process) is seen only through the provider's database notifier, which SQLite does not have. A notifier that fails to start is logged and the observation continues with in-process writes only, so prove an external write against a test database before relying on one. A change to an included relationship does not by itself refresh the root observation.

A plain GET on an observable route is a snapshot. When the subject exposes no readable `Value` property the snapshot answers 202 with `isReady: false`; add `waitForFirstResult=true` to wait, and `waitForFirstResultTimeout=<seconds>` to bound the wait (default 30 seconds; 408 when it expires). An application-owned `BehaviorSubject<T>` has a current value and answers 200.

Always add `waitForFirstResult=true` to a plain GET on a MongoDB `Observe()` query. Without it the request answers 202, never an empty collection, and can leave the database watcher that `Observe()` started running, because nothing subscribes to the subject or disposes it. With it Arc subscribes, returns the first result that the emission guards allow and disposes the subscription. A suppressed emission is skipped and the wait continues until an allowed emission, a terminal verdict (403 or 503), the timeout (408), or the source failing or completing before any allowed result (500). This waiting applies to an observable subject; an `IAsyncEnumerable<T>` snapshot runs to completion instead, leaves out suppressed items and answers 200 with the allowed ones, even when that is none.

`ObserveSingle` and `ObserveById` emit `null` when no document matches: on the first read, after the document is deleted (including removal through `[RemovedWith<T>]` on a Chronicle read model), or when an update moves it out of the filter. That is neither an error nor the end of the subscription; a later match emits a value again. The client keeps the subscription and treats `null` as absence only in a successful result: loading and a failed result are separate states. Straight after a create-and-open flow, absence means the new item has not arrived yet, so show it as pending until the first value appears.

A plain `Subject<T>` has no readable current value, even after `OnNext`; use `new BehaviorSubject<T>(initial)` only when `initial` is a genuine answer. For joined streams observe each contributing collection, re-evaluate on changes to either, and dispose all source subscriptions when the consumer leaves. Do not keep a request-scoped context in a process-wide subject.

For one live query, request its URL with `Accept: text/event-stream` or upgrade to WebSocket. For multiplexing, connect to `/.cratis/queries/ws`, then send `{"type":"Subscribe","queryId":"zone-view","revision":1,"payload":{"queryName":"Parking.Permits.Listing.ParkingPermit.PermitsInZone","arguments":{"zone":"north"},"transferMode":"delta"}}`. Alternatively open GET `/.cratis/queries/sse`; use its Connected ID in a JSON POST to `/.cratis/queries/sse/subscribe` with `connectionId`, `queryId`, `revision`, and the same payload under `request`. POST those three identifiers without `request` to `/.cratis/queries/sse/unsubscribe`. Keep control requests on the same server instance, or set `ArcOptions.Query.SingleRequestSubscribe` (off by default; refuses foreign origins) so the GET's `subscribe` parameter (base64url JSON) carries the first subscription. After reconnect, subscribe afresh; do not replay an old delta against stale state.

The two SSE control POSTs answer 400 for a missing required value or an invalid revision, 404 for a connection that is unknown or belongs to another caller or another endpoint group (the cases are indistinguishable on purpose) and 200 once processed; subscribe answers 401 when the query is refused while the subscription is being established. A denial at a later emission arrives on the stream, not as a status. 200 means the request was processed, not that data arrived: read the stream for results and errors.

A hand-written hub client that can retry opts in to `Unavailable` frames (see Emission guards) by adding `supportsUnavailable=true` to the WebSocket upgrade URL or to the SSE stream GET; the server confirms with `supportsUnavailable: true` in `Connected`. The SSE subscribe POST cannot opt in. The frame is sent only for a subscription whose subscribe carried a `revision`; it carries that revision and no data. Retry that subscription alone with a higher revision and backoff. Arc's own client does this already.

The WebSocket transports use ASP.NET Core's WebSocket middleware: add `app.UseWebSockets()` to the host ahead of the Arc call that maps endpoints. Server-sent events need no extra middleware.
