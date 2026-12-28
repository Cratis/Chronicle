<!-- cratis-ai-managed: skills/cratis-arc-expose-query/references/typescript.md -->
# Expose an Arc query in TypeScript

## Contents

- Declare a read model and its queries
- Bind parameters
- Query options
- Authorization and argument validation
- Return shapes
- Route and HTTP method
- Observable sources
- Wire transports
- Subscription lifetime and caller-scoped rows
- Chronicle-backed read models
- Protected MongoDB results
- Query filters
- Renderers
- Read-model interceptors
- Emission guards
- Options
- Low-level definitions
- Run a query in process
- Not supported in this SDK

`ParkingPermit`, `Permits` and the other names below are illustrative; use the application's own domain language.

## Declare a read model and its queries

A read model is a class marked `@readModel()`. A query is a **static** method on it marked `@query(...)`. Other static methods are helpers and get no route.

```typescript
import { field } from '@cratis/fundamentals';
import { query, readModel } from '@cratis/arc.core';
import type { BehaviorSubject } from 'rxjs';
import { PermitId } from '../PermitId.js';
import { ZoneName } from '../ZoneName.js';
import { Permits } from '../Permits.js';

@readModel()
export class ParkingPermit {
    @field(PermitId) id!: PermitId;
    @field(ZoneName) zone!: ZoneName;

    @query()
    static allPermits(permits: Permits): ParkingPermit[] { return permits.all(); }

    @query()
    static permitById(id: PermitId, permits: Permits): ParkingPermit | undefined { return permits.byId(id); }

    @query()
    static observeAllPermits(permits: Permits): BehaviorSubject<ParkingPermit[]> { return permits.observeAll(); }
}
```

With the default route settings a class in namespace `Parking.Permits.Listing` maps `GET /api/parking/permits/listing/all-permits` and `.../permit-by-id?id=<uuid>`. `@field` declares the wire shape; the proxy generator reads the same declarations.

`@query()` on an instance or private method throws when the class loads. `@roles`, `@authorize`, `@allowAnonymous` or `@path` on a static method without `@query()` fails at `build()`.

Use an ESM Node project (`"type": "module"`, TypeScript `NodeNext`, standard decorators), `@cratis/arc.core`, `@cratis/fundamentals`, `@opentelemetry/api`, and the `@cratis/arc.proxygenerator` development tool. Install RxJS for RxJS sources; async iterables do not require it. Generate artifact metadata before compiling. In the Node entry point, load the generated metadata, register the store, and discover the feature directory before building. The generator and server must use the same namespace and route settings.

```typescript
import { ArcApplication } from '@cratis/arc.core';
import { metadata } from './Features/generatedMetadata.js';

const builder = ArcApplication.createBuilder();
builder.useGeneratedMetadata(metadata);
builder.services.addSingleton(Permits); // stateless store; never cache caller context here
await builder.discover(new URL('./Features/', import.meta.url));
const app = await builder.build();
await app.run();
```

## Bind parameters

| Descriptor | Binds |
| --- | --- |
| `argument(name, Type)` | A required named argument from the query string or QUERY body |
| `argument(name, Type, { optional: true })` | An optional argument; type the parameter `T \| undefined`, not `name?: T` |
| `argument(name, Array, { elementType: Type })` | A repeated GET key or JSON array, each element decoded to `Type` |
| `service(Token)` | A service from the request's (or subscription's) scope |
| `queryOptions()` | The request's paging and sorting as `QueryOptions` |
| `callerIdentity(name, 'id' \| 'userName')` | The caller's `sub` claim, or `preferred_username` falling back to the principal name. It is not a wire argument: a request value under that name is dropped, and an unidentified caller gets 403 before parsing. Registration checks the parameter names in the running JavaScript, so keep them through bundling or minifying |

Default: install generated artifact metadata (see `cratis-arc-generate-proxies` where installed). Bare `@query()` is then enough: a primitive, concept or array of them becomes an argument, and a concrete class becomes a service. Without generated metadata, list one descriptor per parameter in signature order:

```typescript
@query(argument('id', PermitId), service(Permits))
static permitById(id: PermitId, permits: Permits): ParkingPermit | undefined { return permits.byId(id); }
```

Explicit descriptors win over generated ones. A parameter nobody describes fails at `build()` with `Unbound parameters`; TypeScript error TS1241 on `@query(...)` means the descriptors do not match the signature.

GET binding rules:

- Names match case-insensitively. An undeclared argument answers 400.
- Numbers and booleans convert from text; an invalid value (such as a malformed UUID) answers 400.
- A key may repeat only for an array argument; keep casing identical across repetitions. For example, `?zones=N&zones=S` binds `argument('zones', Array, { elementType: String })`.
- `page`, `pageSize`, `sortBy` and `sortDirection` are reserved and never reach the arguments.
- Use HTTP QUERY for structured arguments such as nested objects: `{"arguments":{"id":"..."}}`, with paging and sorting beside `arguments`, not inside it.

## Query options

For a provider-cut page, bind `@query(service(Permits), queryOptions())` to `static byExpiry(permits: Permits, options: QueryOptions)`. Pass `options` into the filtered store read; return `queryPage(items, totalItems, options.sorting)` only after applying that sort before the cut. For example, a QUERY body can carry `{"arguments":{},"paging":{"page":0,"pageSize":20},"sorting":{"field":"expiry","direction":"asc"}}`.

The first argument of `@query` may be an options object:

| Option | Meaning |
| --- | --- |
| `observable: true` | Declares a live query. Required when generated metadata is not installed; inferred from the return type otherwise |
| `argumentsModel: Class` | A class whose `@field`s mirror the arguments, so a `QueryValidator` can validate them together |
| `httpMethod: QueryHttpMethod.Get \| Query \| Auto` | The verb the generated client uses |
| `treatWarningsAsErrors: true` | Treat warnings as errors in the generated client; the server uses fixed allowed severity `Warning` |

`@readModel({ namespace: 'Parking.Permits.Listing' })` sets the discovery namespace explicitly when it should not come from the file location.

## Authorization and argument validation

Put `@authorize('permit-reader')` beside `@query()` to require the registered policy, `@roles('Dispatcher')` for role-based admission, or `@allowAnonymous()` for a deliberately public query. Do not accept principal or tenant as evidence from an argument.

```typescript
class ZoneSearch { @field(ZoneName) zone!: ZoneName; }

@validator(ZoneSearch)
class ZoneSearchValidator extends QueryValidator<ZoneSearch> {
    constructor() {
        super();
        this.ruleFor(input => input.zone).notEmpty();
    }
}
// Inside ParkingPermit:
// @query({ argumentsModel: ZoneSearch }, argument('zone', ZoneName), service(Permits))
// static inZone(zone: ZoneName, permits: Permits): ParkingPermit[] { return permits.inZone(zone); }
```

Register the validator with `builder.add(ZoneSearchValidator)` or discover it. The model fields must match the argument descriptors. Without an arguments model, supplied non-null arguments still undergo concept validation. Failed validation returns 400 without reading storage.

## Return shapes

| The method returns | The caller gets |
| --- | --- |
| An array of the model | `data` is the array, sorted and paged in memory on request |
| One model | `data` is the object |
| `undefined` or `null` | HTTP 200, `isSuccess: true`, no `data` property |
| `queryPage(items, totalItems, sorting?)` | `data` is `items`; `paging` reports the supplied total |
| A value a registered renderer accepts | What the renderer produces |
| An observable source | A live query |
| A promise of any of these | The awaited value |

Absence is an answer, never a 404. A thrown error becomes a failed result with status 500. Let storage failures throw; never return `undefined` or `[]` for them. With generated metadata the value is checked against the declared return type, so declare `ParkingPermit | undefined` when absence is possible.

## Route and HTTP method

The route is `/<routePrefix>/<namespace segments>/<method name>` in kebab case. `generatedApis` on the builder sets `routePrefix`, `segmentsToSkipForRoute`, `includeQueryNameInRoute` and `enableQueryHttpMethod` for the whole application. `@path('/api/permits/all')` on a method pins one route and overrides `@path` on the class.

Ensure CORS permits QUERY for a cross-origin client using it. The route convention skips zero namespace segments by default; query identity includes the owning class even when the route does not.

Every query is served on GET and QUERY. `generatedApis: { enableQueryHttpMethod: false }` leaves GET only; QUERY then answers 405.

## Observable sources

| Source | Snapshot GET | Notes |
| --- | --- | --- |
| RxJS `BehaviorSubject<T>` | 200 with the current value | The default for state the application holds |
| RxJS `Subject<T>` or `Observable<T>` | 202 with `isReady: false` without a readable current value | Add `waitForFirstResult=true` to wait |
| RxJS `ReplaySubject<T>` | 202, even after an emission | A waiting GET receives the buffered value |
| `AsyncIterable<T>` | 202 without a readable current value | Needs no RxJS |
| `MongoCollection.observe(filter?)` | 200 with the current list | Re-reads on every change in the collection |
| `MongoCollection.observeById(id)` | The document, or `null` while absent | Reacts only to its own document |
| `MongoCollection.observeIterable(filter?)` / `observeByIdIterable(id)` | As above | Async-iterable forms |
| Drizzle read models `observe(filter?)` | 200 with the current rows | Emits after an announced change |
| Drizzle read models `observeById(key)` | The row, or `null` while absent | One live row |
| `ChronicleReadModels.observeAll` / `observeById` | Snapshot, then updates | See below |

`CurrentValueSubject` is deprecated; use `BehaviorSubject` or `Subject`. MongoDB observation needs a replica set or sharded cluster.

For a registered Mongo model resolve `mongoCollection(ParkingPermit)` in scope, then return `collection.observe({ holder: verifiedHolder })` or `collection.observeById(id)` after enforcing access. A filtered collection observes that collection only, not dependencies of a join. For Drizzle enable `observation: DrizzleObservation.InProcess` in `withDrizzle` and call `handle.notifyChanged(ParkingPermit)` after changing the registered table. For cross-process PostgreSQL notifications choose `DrizzleObservation.PostgreSQLNotify` with a listener factory and application-installed change triggers instead; a local bus cannot see external writes.

Emit `undefined` for "looked and nothing is there" (200, ready, no `data`). Stay silent only when the answer is not known yet (202). A source that errors ends the subscription with a failed result.

Every emitted array is sorted and paged in memory per subscriber, so generated proxies can page a bounded observable array (`useWithPaging`, `useSuspenseWithPaging`). A model-bound observable query cannot return `queryPage`; generated metadata rejects it when the application is built. A provider-cut live page, such as Drizzle's `observePage(filter, options)`, serves only a low-level `defineObservableQuery`, and generated proxies cannot consume it. From a model-bound query return `observe()` and narrow the filter.

A plain source does not become a current-value source after emitting. On the query URL, `?waitForFirstResult=true&waitForFirstResultTimeout=2` waits for one delivery. Timeout is in seconds (default 30, positive decimal up to 120): expiry returns 408; completion before any value returns 500.

## Wire transports

- One live query: GET its route with `Accept: text/event-stream`, or upgrade that route to WebSocket on a host with upgrades attached. The standalone host handles upgrades; Express needs `middleware.injectWebSocket(listener)` and separate upgrade authentication, not just HTTP middleware.
- Many queries: open `/.cratis/queries/ws`, wait for `Connected`, then send e.g. `{"type":"Subscribe","queryId":"permits","revision":1,"payload":{"queryName":"Parking.Permits.Listing.ParkingPermit.observeAllPermits","transferMode":"full"}}`. To stop, send `{"type":"Unsubscribe","queryId":"permits","revision":1}`. Use a new higher revision for a replacement subscription.
- Alternatively GET `/.cratis/queries/sse`. POST JSON to `/.cratis/queries/sse/subscribe` with `connectionId` from `Connected.payload`, `queryId`, `revision`, and `request` containing the same payload as above. POST the same identifiers without `request` to `/.cratis/queries/sse/unsubscribe`. Keep tenant and caller consistent across stream and controls. EventSource cannot set bearer headers; use the authenticated session cookie, not an identity display cookie. With `query: { singleRequestSubscribe: true }` in `ArcOptions` (off by default), `GET /.cratis/queries/sse?subscribe=<base64url JSON with queryId, revision and request>` starts the first subscription in the stream request, so it does not need a second request to reach the same instance (later POSTs still do). Only same-origin or `allowedOrigins` callers may use it (else 403); disabled or malformed gives 400, over 4 KiB 414. Keep secrets out of the URL.
- `full` sends each snapshot. `delta` sends initial array data, then `changeSet` with `added`, `replaced`, `removed`; scalars remain full. Use a stable unique `id` (property name case-insensitive); without reliable IDs the comparison uses JSON set membership. Use full for order-only changes. Identity matching is not an access check.

## Subscription lifetime and caller-scoped rows

- Each subscription runs the query method once, after authorization and validation, in its own service scope, and then follows the returned source.
- `currentContext()` returns the execution context; its `signal` aborts when the subscription ends.
- Authorization runs once at open. Use an emission guard when access must be re-checked while the stream runs.
- A role decides who may subscribe, not which rows they see. Filter in the producer:

```typescript
@query({ observable: true })
static myPermits(): Observable<ParkingPermit[]> {
    const caller = currentContext()?.principal?.id;
    if (!caller) throw new Error('Missing verified caller');
    return permitStore.observeForHolder(caller);
}
```

Here `permitStore` applies the verified holder predicate in storage. For an application-owned RxJS source return a teardown from `new Observable(subscriber => { const stop = feed.listen(item => subscriber.next(item)); return () => stop(); })`; do not leave the listener running on disconnect.

## Chronicle-backed read models

One class can be both the Arc read model and the Chronicle read model: keep Arc's `@readModel()` and let a Chronicle projection or reducer target the class. Inject the tenant-scoped `ChronicleReadModels` from `@cratis/arc.chronicle`:

```typescript
@query({ observable: true }, service(ChronicleReadModels))
static allPermits(models: ChronicleReadModels): Observable<ParkingPermit[]> {
    return models.observeAll(ParkingPermit, permit => permit.id.toString());
}
```

| Member | Returns |
| --- | --- |
| `getAll(Type)` | Every instance in the tenant |
| `getById(Type, id)` / `findInstanceById(Type, id)` | One instance or `null` |
| `observeAll(Type, key?)` | `Observable<T[]>`: snapshot, then the list on every change. Pass a key selector when the identity is not a plain `id` |
| `observeById(Type, id)` | `Observable<T \| null>` |
| `watch(Type)` / `watchIterable(Type)` | Individual changesets |
| `getStore()` | The tenant's event store |

An append acknowledges persistence, not projection catch-up; an active projection is eventually consistent. Pass `ChronicleReadConsistency.Immediate` to `getById`, `findInstanceById` or `getAll` only for a `@passive` model-bound projection, which the kernel computes on demand; for an active projection the read throws. To make a write visible to the next query instead, set `completionTimeoutMs` on a `defineChronicleCommand` definition (which uses only its own value), or on `withChronicle` for events a command returns from `handle()` or applies through a command aggregate, which Arc appends as one batch after the command succeeds. An SDK `eventLog.append(...)` called inside `handle()` bypasses that batch and does not wait. After a successful append the command waits until the event log's observers have caught up to the appended tail. The wait does not name the appended event types, so an observer included in it that does not handle those types can hold it to the timeout; the command then reports an exception although its events are stored. Enable it only where you have confirmed no such observer delays the wait; otherwise let the client tolerate the lag.

When the application also uses `withMongoDB`, a projected read model can be read through `MongoCollection.queryPage` and `observe` only if Chronicle writes it where that integration reads. Arc aligns the collection name automatically only when `withChronicle` creates the Chronicle client from a `connectionString`, you pass no `readModelNamingPolicy`, and the model class is listed in `withMongoDB`'s `readModels`. The database must match as well: set `withMongoDB`'s `database` to the event store name, and append each tenant's events to the Chronicle namespace named by its tenant id, as `withChronicle` does (a `defineChronicleCommand` `namespaceForContext` must return the same). With your own Chronicle `client` or your own naming policy, align the collection names yourself (`resolveMongoCollectionName` from `@cratis/arc.mongodb` gives the name Arc reads).

## Protected MongoDB results

`withChronicle(builder, options)` registers a scoped `ChronicleReadModelInterceptor` for discovered protected models. For a read model with encrypted or personal fields read through MongoDB:

- Use typed `MongoReadModels` with the model registered through `withChronicle`.
- Return the complete document directly, in an array, or in `queryPage`. Any other wrapper fails release. Do not map or copy before returning.
- Typed reads reject MongoDB `projection` options.
- Release fails closed on a subject or tenant mismatch, undeclared fields, a missing schema, or non-JSON driver values.
- Untyped reads and raw change documents contain stored ciphertext; never forward them.
- Release is not authorization. Filter by the verified caller separately.

## Query filters

Filters run for snapshots and once when a subscription opens, never per emission.

```typescript
@authorizationQueryFilter()
class TenantGate implements AuthorizationQueryFilter {
    onPerform(context: QueryContext): QueryResult | void {
        if (!context.tenantId) return unauthorizedQueryResult(context);
    }
}

@queryPipelineFilter()
class RequireTerm implements QueryPipelineFilter {
    onPerform(context: QueryContext): QueryResult | void {
        const name = context.operationName;
        if ((name === 'search' || name?.endsWith('.search')) && !(typeof context.query === 'object' && context.query && 'term' in context.query && context.query.term)) {
            return queryFilterResult(context, { validationResults: [validation('Term is required', ['term'])] });
        }
    }
}

builder.add(TenantGate, RequireTerm);
```

Arc first checks the query's declared authorization and parses its arguments; authorization filters run next (they see the raw input when parsing failed), then pipeline filters, all before validators and the query method are constructed. Over HTTP (a snapshot or a direct SSE request) a denial answers 403 with no data and a thrown filter answers 500; a subscription through the query hub receives an unauthorized or error frame instead. `operationName` is the namespace-qualified declaration name, or the bare name when the declaration has no namespace, so match both forms (or one exact name); `RequireTerm` may skip a context with no name, but a filter that gates access by name must deny when it is absent. Tokens can be registered instead with `builder.addAuthorizationQueryFilter(token)` and `builder.addQueryPipelineFilter(token)`; a token in both groups fails at `build()`. A thrown filter fails closed. There is no availability filter in this SDK.

## Renderers

A `QueryRenderer` accepts a provider-owned query object and returns the page the provider cut.

```typescript
@queryRenderer()
class PermitSearchRenderer implements QueryRenderer {
    canRender(value: unknown): boolean { return value instanceof PermitSearch; }
    async render(value: unknown, context: ExecutionContext, options: QueryOptions) {
        const search = value as PermitSearch;
        return queryPage(await search.page(options.paging, options.sorting), await search.count(), options.sorting);
    }
}
builder.add(PermitSearchRenderer);
```

The first accepting renderer in registration order owns sorting and paging. Report the total over the whole authorized result, not the size of the page. `builder.addQueryRenderer(token)` registers a scoped token.

## Read-model interceptors

```typescript
@readModelInterceptor()
class TrimZone implements ReadModelInterceptor<ParkingPermit> {
    readonly model = ParkingPermit;
    intercept(permit: ParkingPermit): ParkingPermit {
        const copy = new ParkingPermit();
        copy.id = permit.id;
        copy.zone = new ZoneName(permit.zone.value.trim());
        return copy;
    }
}
builder.add(TrimZone);
```

- Runs on one-shot results, observable snapshots and each emission, after rendering.
- Matches the exact runtime class of the top-level result, each array item and each `queryPage` item; not nested instances.
- Return a replacement; never mutate a model another subscriber may share.
- A failed interception fails the result.
- `interceptRawDocument(document, provenance)` handles untyped documents that a query marked with `markRawReadModelDocument(document, { model, tenantId, subject })`; omission fails closed for such documents. A marked document may only be the top-level result, an array item or a `queryPage` item. Never pass a protected raw document through unchanged.
- An interceptor registered as a service under its own token is added with `builder.addReadModelInterceptor(token)` instead of `builder.add(Class)`.
- Implement the optional `isReleased(model)` to make Arc fail any result that contains an unreleased instance of the model, wherever it appears.

## Emission guards

```typescript
export const activeSession = serviceToken<ObservableEmissionGuard>('activeSession');

export class ActiveSessionGuard implements ObservableEmissionGuard {
    check(emission: ObservableEmissionContext): ObservableEmissionDecision {
        return emission.context.principal
            ? ObservableEmissionDecision.Allow
            : ObservableEmissionDecision.DenyAndTerminate;
    }
}

const builder = ArcApplication.createBuilder({ query: { observableEmissionGuards: [activeSession] } });
builder.services.addScoped(activeSession, () => new ActiveSessionGuard());
```

| Decision | Effect |
| --- | --- |
| `Allow` | Deliver the result |
| `Suppress` | Withhold it; a snapshot answers 202 |
| `DenyAndTerminate` | End the subscription; a snapshot answers 403 |

## Options

`query` on the builder options takes:

| Option | Controls |
| --- | --- |
| `keepAliveIntervalMs` | Keep-alive on streams |
| `allowedOrigins` | Trusted origins for WebSocket and SSE requests, including the `subscribe=` GET; a list or a callback |
| `observableEmissionGuards` | Guard tokens, in order |
| `enableObservableHealth` | The opt-in live health query |
| `maxObservableSubscriptions`, `maxObservableSubscriptionsPerCaller` | Subscription budgets |
| `maxObservableHubConnections`, `maxObservableHubConnectionsPerCaller`, `maxObservableHubSubscriptionsPerConnection` | Hub budgets |
| `maxObservableInboundFrames`, `maxObservableOutboundFrames`, `maxObservableInboundFrameBytes`, `maxObservableOutboundFrameBytes`, `maxObservablePendingEmissions`, `maxObservableTombstones` | Frame and backlog limits |
| `observableHandshakeTimeoutMs`, `observableShutdownTimeoutMs` | Connection timeouts |

Defaults: 4096 subscriptions globally and per caller, 512 hub connections globally and per caller, 256 subscriptions per hub, 256 inbound and outbound frames and 256 pending emissions. Frame sizes default to 64 KiB inbound and 1 MiB outbound; 1024 unsubscribe tombstones. Handshake and shutdown each allow 10 s. Keep-alive defaults to 30 s; zero disables it. Set smaller per-caller limits on public hosts. Anonymous callers behind the same proxy may share a budget. `allowedOrigins` also protects SSE controls; same-origin is allowed by default.

`query: { enableObservableHealth: true }` exposes `/.cratis/queries/health` for authenticated callers to inspect their own tenant/principal's hub connections and subscriptions, not direct streams or fleet-wide statistics.

## Low-level definitions

`defineQuery` and `defineObservableQuery` declare a query from a name, a Zod schema and a `perform` or `observe` callback, and are passed to `new ArcServer({ queries, observableQueries })`. They need no decorators or build step, but they get no generated metadata and no model-bound proxies. Use them only for a host without the decorator toolchain.

## Run a query in process

`app.server.performQuery(name, input, context, options?)` runs a query by its full name through authorization, binding, validation and the query method, and takes the same paging and sorting options as a request. Use it from application code and specs instead of calling the static method, which skips authorization, validation, rendering and interception.

```typescript
const result = await app.server.performQuery('Parking.Permits.Listing.ParkingPermit.permitById', { id }, context);
if (!result.isAuthorized || !result.isValid || result.hasExceptions) reportFailure(result.correlationId, result.isAuthorized, result.validationResults, result.exceptionMessages);
else if (!result.isReady) showPending();
else showPermit(result.data); // a ready lookup can still have no match
```

`isValid` and `hasExceptions` distinguish rule failures from execution errors; `paging` describes the result independently of `data`. An unknown query identity throws. For a low-level snapshot, e.g. `defineQuery({ name: 'ZoneCount', schema: z.object({ zone: z.string() }), perform: ({ zone }) => store.count(zone) })`; for a live definition use `defineObservableQuery` with `observe: ({ zone }) => store.observeCount(zone)` instead.

## Not supported in this SDK

- No pluggable verb-specific request reader or model-bound controller declaration. Use the standard GET/QUERY binder, or implement a separate host route and own its binding, authorization and response contract.
- No model-bound supplied-value wrapper or descriptor default: bind optional input as `T | undefined` and apply a domain default in the method. For arbitrary string-keyed maps use a structured QUERY body with an explicit low-level Zod schema, not repeated map keys.
- No dedicated query availability filter: use a pipeline filter for admission or report a service failure; do not label an unavailable dependency as unauthorized.
- No built-in calendar-boundary re-evaluation or declarative topic watch list. Combine provider changes with an application-owned cancellable observable for dependent changes or clock ticks.
