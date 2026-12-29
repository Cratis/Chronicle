<!-- cratis-ai-managed: skills/cratis-arc-expose-query/references/kotlin.md -->
# Expose an Arc query in Kotlin

## Contents

- Declare a read model and its queries
- Method requirements
- Parameters
- Return shapes
- Route and HTTP method
- Observable sources
- Chronicle-backed read models
- Query filters
- Renderers
- Read-model interceptors
- Emission guards
- Configuration
- Run a query in process
- Not supported in this SDK

`ParkingPermit`, `PermitRepository` and the other names below are illustrative; use the application's own domain language.

## Declare a read model and its queries

In a Spring Boot servlet application apply the `io.cratis.arc` Gradle plugin, set `cratisArc.moduleName`, and include `io.cratis:arc-spring-boot-starter` and `org.springframework.boot:spring-boot-starter-webmvc`. For the Mongo example include `io.cratis:arc-spring-data-mongodb`; use `io.cratis:arc-spring-data-jpa` for JPA instead.

Annotate the result type with `@ReadModel`. Put each query on its companion object with `@JvmStatic`. KSP generates the performer and the manifest that proxy generation reads.

```kotlin
package permits

import io.cratis.arc.artifacts.FromServices
import io.cratis.arc.artifacts.ReadModel
import io.cratis.arc.queries.QueryContext
import io.cratis.arc.springdata.mongodb.MongoObservableQuery
import io.cratis.arc.springdata.mongodb.observe
import kotlinx.coroutines.flow.Flow
import org.springframework.data.mongodb.core.query.Criteria

@ReadModel
data class ParkingPermit(val id: String, val zone: String) {
    companion object {
        @JvmStatic
        fun allPermits(@FromServices permits: PermitRepository): List<ParkingPermit> = permits.all()

        @JvmStatic
        suspend fun permitById(id: String, @FromServices permits: PermitRepository): ParkingPermit? =
            permits.byId(id)

        @JvmStatic
        fun permitsInZone(zone: String, context: QueryContext, @FromServices queries: MongoObservableQuery): Flow<List<ParkingPermit>> =
            queries.observe<ParkingPermit>(Criteria.where("zone").`is`(zone), tenantId = context.tenantId)
    }
}
```

## Method requirements

- The method is a public, non-generic, non-overloaded `@JvmStatic` companion function.
- Its return contains the enclosing read model. A companion helper returning something else is ignored.
- An instance method on a `@ReadModel` fails compilation.
- `@Path`, `@QueryHttpMethod` or `@QueryTransport` on a method declares it a query; an invalid return then fails compilation instead of being ignored.

## Parameters

| Parameter | Bound from |
| --- | --- |
| Unannotated | The caller, by name (case-insensitive) |
| `@FromServices` | The Spring container |
| `@CallerIdentity(CallerIdentityPart.ID)` or `USER_NAME` (non-null `String`) | The verified principal (`sub`, or `preferred_username` then the principal name); not a client argument, so a request value is discarded and a caller without the claim gets 403 |
| `QueryRequest` (exact, non-null) | The request: `arguments`, `paging`, `sorting` |
| `QueryContext` (exact, non-null) | The execution context: principal, tenant, correlation |
| Spring Data `Pageable` / `Sort` (exact, non-null) | The request's paging and sorting; requires an exact Spring Data `Page<T>` return; see `cratis-arc-page-query` (where installed) |

- Up to six caller parameters may have Kotlin defaults (for example `zone: String = "central"`): when the caller omits it, the default expression runs. An explicit `null` is a supplied value and is accepted only by a nullable parameter.
- `page`, `pageSize`, `sortBy` and `sortDirection` are reserved names.
- `zones: List<String>` binds `?zones=A&zones=B` or `{"arguments":{"zones":["A","B"]}}` with QUERY. A repeated scalar or case-colliding names are malformed. For shared model validation use a concrete typed argument with explicit QUERY preference, not GET or an observable subscription.
- With a Jakarta `Validator` bean present, constraints on supplied arguments (and `@Valid` graphs) are checked before the query runs; a violation answers 400.
- Use HTTP QUERY for structured arguments: `{"arguments":{...},"paging":{...},"sorting":{...}}`. Unknown body fields are rejected.

## Return shapes

| Return type | Result |
| --- | --- |
| `T`, `T?` | One model; `null` is a successful empty answer |
| `List<T>`, `MutableList<T>`, `Collection<T>`, `MutableCollection<T>` or `Array<T>` | A collection, paged and sorted in memory on request |
| `QueryPage<T>` or Spring Data `Page<T>` | A page the store already cut |
| `Flow<T>`, `Flow<List<T>>` | A live query |
| `java.util.concurrent.Flow.Publisher<T>` / `Publisher<List<T>>` | A live query |
| RxJava 3 `Observable<T>`, `ObservableSource<T>`, `Subject<T>` | A live query; needs the optional `io.cratis:arc-rxjava3` artifact (Maven Central from 7.28.0) |

An RxJava `Observable` cannot be slowed down: Arc buffers 64 values, and a producer that outruns the subscriber beyond that fails the stream. Slow a fast source down before returning it (for example `throttleLatest`), or expose a `Flow`. To consume an RxJava source inside your own `Flow` code, `asKotlinFlow()` (`io.cratis.arc.rxjava3`) gives the same bridge.

`reactor.core.publisher.Flux` and `org.reactivestreams.Publisher` are rejected at compile time. `suspend` functions are supported.

## Route and HTTP method

Without `@Path`, the route is derived from `cratis.arc.endpoints` settings: prefix, package segments minus the skipped ones, and the method name. `@Path("/api/permits/by-id")` on a function, or on the class for all its queries, pins the path exactly.

`@QueryHttpMethod(QueryHttpMethodType.GET)` (or `QUERY`) sets which verb the generated client uses. Without the annotation the preference is `AUTO`: QUERY first, GET as fallback. Put it on the `@ReadModel` class for a default and on a function to override. The server accepts GET always and QUERY while `enable-query-http-method` is true.

`@QueryTransport(QueryTransportType.OBSERVABLE)` asserts a supported streaming return, and `REQUEST_RESPONSE` asserts a snapshot return. Neither adapts an unsupported type: a mismatch fails compilation.

## Observable sources

| Source | Snapshot GET | Use for |
| --- | --- | --- |
| `MutableStateFlow` / `StateFlow` | 200 with the current value | State the application holds |
| Cold `Flow` or a `Flow.Publisher` | 202 not ready, unless `waitForFirstResult=true` | A stream with no current value |
| `MongoObservableQuery.observe<T>(criteria?)` / `observeList` | Re-read after each change | A live list from MongoDB |
| `MongoObservableQuery.observeSingle<T>(criteria)` | First match | One live document by filter |
| `MongoObservableQuery.observeById<T>(id)` | The document | One live document by id |
| `MongoObservableQuery.observeShared<T>(...)` | Shared `SharedFlow<List<T>>` | Many subscribers sharing one observation |
| `JpaObservableQuery.observe` / `observeList` / `observeSingle` / `observeById` / `observeShared` | Re-read after change | Live results from JPA |

The reified extensions are top-level functions: import them by name, such as `io.cratis.arc.springdata.mongodb.observe`. Every method also takes a `tenantId`; pass it explicitly in a multi-tenant application. MongoDB observation needs a replica set or sharded cluster.

```kotlin
@Component
class PermitSource {
    private val permits = MutableStateFlow<List<ParkingPermit>>(emptyList())
    fun observe(): Flow<List<ParkingPermit>> = permits
    fun publish(updated: List<ParkingPermit>) { permits.value = updated }
}
```

For a first-value lookup use `?waitForFirstResult=true&waitForFirstResultTimeout=2` (seconds); the host caps it by both its snapshot wait and request timeout. Expiry returns 408, not 202. A Mongo or JPA single observation emits a match, not a null on absence. Share one upstream observation with `queries.observeShared<ParkingPermit>(scope, tenantId = context.tenantId)`. JPA refreshes on in-process committed changes; cross-process writes need a custom `DatabaseChangeNotifier`. For a callback source use `callbackFlow { val h = source.listen { trySend(it) }; awaitClose { h.close() } }` so cancellation unregisters the listener.

Transports: SSE with `Accept: text/event-stream`; WebSocket by upgrading the query route; the shared hub at `/.cratis/queries/ws` or `/.cratis/queries/sse`. WebSocket routes exist only when `org.springframework.boot:spring-boot-starter-websocket` is on the application classpath.

On the SSE hub take the connection ID from `Connected`, then POST `{"connectionId":"…","queryId":"permits","request":{"queryName":"…","arguments":{"zone":"A"},"transferMode":"full"}}` to `/.cratis/queries/sse/subscribe`. POST the same connection ID and query ID to `/.cratis/queries/sse/unsubscribe` to stop just that subscription. Each subscription captures its own arguments and access context. With `cratis.arc.observable-queries.single-request-subscribe=true`, `GET /.cratis/queries/sse?subscribe=<base64url>` (the subscribe JSON without `connectionId`) subscribes in the opening request, so startup needs no instance affinity.

A subscriber chooses `transferMode` `full` (complete snapshot each time) or `delta` (first a snapshot, then change sets). Omission sends both snapshot and change set on each delivery. Deltas do not encode reordering; missing, duplicate or null keys fall back to serialized membership (add/remove only). Give list items a stable, unique identity so deltas can report replacements.

## Chronicle-backed read models

With the Chronicle integration and the read-model types listed in the `artifacts.readModels` of `ChronicleOptions`:

- Query the stored read model with a repository or `MongoObservableQuery` as above.
- `ChronicleReadModelInterceptor` passes each listed read model through Chronicle's release operation before one-shot and observable results leave the pipeline, so compliance-protected values need no release code in the query.
- With a tenant-resolved Chronicle event store, `store.readModels.getInstanceByKey(ParkingPermit::class, id)` is a suspending optional keyed lookup. For a persisted window use `store.readModels.materialized.getInstances(ParkingPermit::class, take = 25)` or return `store.readModels.materialized.observeInstances(ParkingPermit::class, take = 25)` for updates. `store.readModels.watch(ParkingPermit::class)` emits change sets, not model snapshots. Do not substitute replay-based `getInstances` for a materialized page.

## Query filters

Prefer `@Authorize(policy = "permit-office")` with a registered policy, `@Roles("inspector")` for role admission, or `@AllowAnonymous` only for public data. Filter rows in the repository using the trusted context, not a caller-supplied identity. For application-wide admission:

```kotlin
class PermitOfficeFilter : QueryFilter {
    override suspend fun execute(context: QueryContext): QueryResult<*> =
        if (context.principal.isInRole("permit-office")) QueryResult.success<Any>(context.correlationId)
        else QueryResult.unauthorized<Any>(context.correlationId)
}
```

Register the filter as a Spring bean. Implement `AuthorizationQueryFilter` instead when the decision must run in the authorization stage, before validation. Filters run for snapshots and once per subscription. For request-dependent validation register a `QueryValidator` bean, for example:

```kotlin
@Component
class PermitNumberValidator : QueryValidator {
    override val queryName = FullyQualifiedQueryName("permits.ParkingPermit.permitById")
    override suspend fun validate(request: QueryRequest, context: QueryContext): List<ValidationResult> =
        if ((request.arguments["id"] as? String).isNullOrBlank())
            listOf(ValidationResult.error("Supply a permit number", listOf("id")))
        else emptyList()
}
```

Use `@TreatWarningsAsErrors` on the class or function when warnings must block execution. Use the generated query identity; `queryName = null` matches all queries.

## Renderers

`QueryRendererFor<T>` converts a provider-owned query object into data and paging; `BlockingQueryRendererFor<T>` is the non-suspending form. Register as a bean. Renderers run sorted by `order()`. The built-in in-memory renderer for iterables applies only when no registered renderer matches the value, so a custom renderer owns sorting and paging for its type; do not add an in-memory stage after a page the store cut.

For example, a `BlockingQueryRendererFor<PermitSearch>` can return `queryType() = PermitSearch::class.java` and implement `renderBlocking(query, current, context)` with `return query.execute(context.request.sorting, context.request.paging)` where the application search returns a `QueryRendererResult(items, pagingInfo)` with the filtered, **unpaged** total. Use a custom performer for a provider type that cannot be a model-bound return.

## Read-model interceptors

```kotlin
@Component
class UppercaseZone : BlockingReadModelInterceptor<ParkingPermit> {
    override fun readModelType() = ParkingPermit::class.java
    override fun interceptBlocking(readModel: ParkingPermit, context: QueryContext) =
        readModel.copy(zone = readModel.zone.uppercase())
}
```

Interceptors run per model instance after rendering, in `order()`, for one-shot and observable results. `InterceptReadModel<T>` is the asynchronous form returning a `CompletionStage<T>`.

## Emission guards

Register a `GuardObservableQueryEmission` bean (or `BlockingObservableQueryEmissionGuard`) to re-check access on every emission.

| Verdict | Effect |
| --- | --- |
| `ALLOW` | Deliver |
| `SUPPRESS` | Withhold this emission; keep the subscription |
| `DENY_AND_TERMINATE` | Send an unauthorized terminal result and cancel |

For example, implement `BlockingObservableQueryEmissionGuard { ctx -> if (access.stillAllowed(ctx)) ObservableQueryEmissionVerdict.ALLOW else ObservableQueryEmissionVerdict.DENY_AND_TERMINATE }`. Guard arguments must be safely copyable; unsupported mutable object graphs fail closed.

The context carries `queryName`, `principal`, `tenantId`, `tenantNamespace`, `arguments`, `data` and `isFirstEmission`.

## Configuration

Under `cratis.arc`:

| Property | Default | Meaning |
| --- | --- | --- |
| `endpoints.route-prefix` | `api` | Prefix for conventional routes |
| `endpoints.segments-to-skip-for-route` | `0` | Leading package segments left out of routes |
| `endpoints.include-query-name-in-route` | `true` | Method name as the last segment |
| `endpoints.enable-query-http-method` | `true` | Serve QUERY beside GET |
| `observable-queries.wait-for-first-result-timeout` | `30s` | Longest wait for a first snapshot value |
| `observable-queries.keep-alive-interval` | `30s` | Hub ping interval |
| `observable-queries.connection-timeout` | `30m` | Longest SSE connection |
| `observable-queries.maximum-connections` | `1000` | Streaming connections; 503 beyond |
| `observable-queries.maximum-subscriptions-per-connection` | `100` | Hub subscriptions per connection |
| `observable-queries.outbound-buffer-capacity` | `64` | Pending frames per connection |
| `observable-queries.maximum-inbound-message-size` | `65536` | WebSocket message bytes |
| `observable-queries.web-socket-enabled` | `true` | Register WebSocket routes |
| `observable-queries.overload-retry-after-seconds` | `5` | WebSocket upgrade overload retry hint; HTTP overload uses `cratis.arc.overload-retry-after-seconds` |
| `observable-queries.allowed-origins` | empty | Browser origins allowed on WebSocket; empty means same-origin only |

The build-time `cratisArc.endpoints` settings must equal the runtime `cratis.arc.endpoints` settings; the starter fails at startup when they differ.

`QueryHealthTracker.snapshot()` and `.observe()` expose diagnostic snapshots in process. `GET /.cratis/queries/health` reports connections, subscribers and identities. Protect it: it requires authentication when Arc authentication handlers are registered. It is not a container liveness probe.

## Run a query in process

`QueryPipeline.perform(request, options)` runs a `QueryRequest` through filters, the performer, renderers and interceptors and returns a `QueryResult`. Use it instead of calling the companion function when authorization and validation must apply.

```kotlin
val request = QueryRequest(permitQueryName, mapOf("id" to id))
val reply = pipeline.perform(request, QueryExecutionOptions(correlationId, principal, services, tenantId, tenantNamespace))
if (reply.isSuccess) consume(reply.data, reply.paging) else handleFailure(reply)
```

Use `isAuthorized`, `validationResults`, `hasExceptions`, `isReady` and `correlationId` to distinguish denial, bad input, execution failure and pending data from a successful missing model. Use coroutine cancellation rather than declaring a cancellation argument. A hand-written adapter can implement `QueryPerformer` (`descriptor`, `fullyQualifiedName`, `suspend fun perform(context: QueryContext): Any?`) and call `registry.register(performer)`; keep descriptor, argument types and actual result consistent. Registration is not KSP manifest generation.

## Not supported in this SDK

- No custom verb-specific request reader: use Arc's binding or a separate Spring controller for a different HTTP contract. For a string-keyed map in QUERY, wrap the map in a concrete request object rather than declaring a top-level generic map parameter.
- No query-selection allowlist or field/identity overrides on `@ReadModel`: keep unrelated factories outside the companion and use a dedicated output type with stable keys.
- No dedicated availability stage: check dependencies in an application filter or service; do not misreport an outage as lack of permission.
- No calendar-boundary or arbitrary topic invalidation declaration: return an application-owned cancellable flow that recomputes at the relevant boundary or after relevant notifications.
- No per-caller connection quota in the observable settings: enforce additional admission limits at the host or gateway. No shared-model GET/live proxy validation: use a snapshot QUERY or scalar live arguments.
