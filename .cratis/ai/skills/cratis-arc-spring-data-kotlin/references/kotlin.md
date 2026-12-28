<!-- cratis-ai-managed: skills/cratis-arc-spring-data-kotlin/references/kotlin.md -->
# Spring Data with Arc in Kotlin

## Contents

- Setup
- Query a repository
- Paging and sorting
- Current state for a command
- Observe MongoDB
- Observe JPA
- Sharing, publishers and callbacks
- Observation options
- Route JPA by tenant
- Route MongoDB by tenant
- Tenant-bound MongoDB access
- Naming policy
- Store concepts
- Command transactions
- Replaceable beans
- Not supported in this SDK
- Common mistakes

All type, property and bean names in the examples (`ParcelView`, `ParcelViewRepository`, `tenantStores` …) are illustrative.

## Setup

Add the integration for the store the application already uses; one is enough.

```kotlin
dependencies {
    implementation("io.cratis:arc-spring-data-jpa:<version>")      // relational
    implementation("io.cratis:arc-spring-data-mongodb:<version>")  // documents
}
```

Each brings the Arc Spring Boot starter and the matching Spring Data starter. Datasource, entity manager, Mongo client and repository discovery stay ordinary Spring Boot configuration. Model-bound queries and commands still need the Arc code generation set up as for any Arc Spring application.

Packages used below:

| Package | Types |
| --- | --- |
| `io.cratis.arc.artifacts` | `ReadModel`, `FromServices`, `Command`, `CommandKey` |
| `io.cratis.arc.queries` | `QueryContext`, `QueryRequest`, `QueryPage` |
| `io.cratis.arc.tenancy` | `TenantId`, `withTenant`, `currentTenant` |
| `io.cratis.arc.springdata.jpa` | everything named `Jpa…`, `DatabaseChange…`, `TransactionAwareDatabaseChangeNotifier` |
| `io.cratis.arc.springdata.mongodb` | everything named `Mongo…`, `TenantAwareMongoOperationsResolver`, `TenantMongoOperations`, `TenantContextMongoAccess` |
| `io.cratis.fundamentals.serialization` | `NamingPolicy`, `DefaultNamingPolicy` |
| `io.cratis.fundamentals.concepts` | `ConceptAs` |

## Query a repository

Queries live on the read model's companion object. `@FromServices` marks the repository as a dependency; unannotated parameters are caller arguments.

```kotlin
import io.cratis.arc.artifacts.FromServices
import io.cratis.arc.artifacts.ReadModel
import jakarta.persistence.Entity
import jakarta.persistence.Id
import org.springframework.data.jpa.repository.JpaRepository

@Entity
@ReadModel
data class ParcelView(
    @Id val id: String = "",
    val destination: String = "",
    val delivered: Boolean = false
) {
    companion object {
        @JvmStatic
        fun all(@FromServices parcels: ParcelViewRepository): List<ParcelView> = parcels.findAll()
    }
}

interface ParcelViewRepository : JpaRepository<ParcelView, String>
```

For MongoDB, map the model with `@Document` and Spring Data's `@Id` and extend `MongoRepository` instead; the query looks the same. Repository fragments and application query services are injected the same way.

To read the captured tenant or principal, add an exact non-null `QueryContext` parameter anywhere in the signature and use `context.tenantId` (`String?`) and `context.tenantNamespace`.

## Paging and sorting

Declare exact non-null `org.springframework.data.domain.Pageable` and `Sort` parameters and return exact `Page<T>`.

```kotlin
@JvmStatic
fun paged(
    pageable: Pageable,
    @FromServices parcels: ParcelViewRepository
): Page<ParcelView> = parcels.findAll(pageable)
```

- Arc fills both from the captured request: zero-based page, one sort field. They are not caller arguments, and callers cannot use the reserved parameter names `page`, `pageSize`, `sortBy` or `sortDirection`.
- Page size zero becomes an unpaged `Pageable` carrying the sort; a blank sort field becomes `Sort.unsorted()`. The `Pageable` already carries the same sort as a separate `Sort` parameter would.
- The returned `Page` becomes Arc's `QueryPage` with the content, the zero-based page number and the pre-page total. An unpaged result reports page size zero.
- Return `Page<T>`, never a list you paged yourself.

Outside generated binding, convert by hand with `JpaQueryRequestAdapter.toPageable(request)`, `JpaQueryRequestAdapter.toSort(request)` and `JpaQueryPageAdapter.toQueryPage(page)`; `MongoQueryRequestAdapter` and `MongoQueryPageAdapter` are identical for MongoDB. They take a `QueryRequest` and a Spring Data `Page`.

## Current state for a command

Request the mapped `@ReadModel` type as a handler parameter. Arc looks it up by the command key in the captured tenant before the handler runs.

```kotlin
@Command
data class RedirectParcel(@CommandKey val id: String, val destination: String) {
    fun handle(current: ParcelView?) {
        // null when no row exists for id
    }
}
```

- `ParcelView?` receives `null` for a missing row. A non-null `ParcelView` makes the row required: a missing row or missing key yields one `dependencyUnavailable` validation result and the handler does not run.
- The key must already be an instance of the persistence identifier type (for a concept identifier, the concept type). It is not coerced.
- Only exact mapped types carrying `@ReadModel` are claimed. JPA entities are claimed with declared ownership, MongoDB documents as a fallback, so JPA, Chronicle or an application provider wins over MongoDB; equal claims fail startup.
- Storage failures stay exceptions; they are not turned into a missing row.
- A JPA read model must have exactly one identifier attribute.

`JpaCommandReadModelResolver.resolve(readModelType, command)` and `MongoCommandReadModelResolver.resolve(readModelType, command)` perform a direct lookup from a command instance and return the model or `null`. They have no tenant context and are only published for a fixed store; do not use them when tenants are routed.

## Observe MongoDB

Requires a replica set or sharded cluster. Inject `MongoObservableQuery` and return the flow from the query. The reified extensions are top-level functions; import each by name.

```kotlin
import io.cratis.arc.springdata.mongodb.observe
import io.cratis.arc.springdata.mongodb.observeById

@JvmStatic
fun undelivered(
    context: QueryContext,
    @FromServices queries: MongoObservableQuery
): Flow<List<ParcelView>> =
    queries.observe<ParcelView>(Criteria.where("delivered").`is`(false), context.tenantId)

@JvmStatic
fun one(
    id: String,
    context: QueryContext,
    @FromServices queries: MongoObservableQuery
): Flow<ParcelView> = queries.observeById<ParcelView>(id, context.tenantId)
```

| Extension | Returns | Use |
| --- | --- | --- |
| `observe<T>(criteria: Criteria, tenantId: String? = null)` for a simple filter; `observe<T>(query: Query = Query(), tenantId: String? = null)` for a sort or limit | `Flow<List<T>>` | Complete list after every relevant change. |
| `observeList<T>(…)` | `Flow<List<T>>` | Same as `observe`; pick the name that reads best. |
| `observeSingle<T>(…)` | `Flow<T>` | First match; emits nothing while there is none. |
| `observeById<T>(id, tenantId)` | `Flow<T>` | One document; unrelated document changes are ignored. |
| `observeShared<T>(scope, …)` | `SharedFlow<List<T>>` | One upstream shared by many collectors. |

`query` is a Spring Data `Query` and may be omitted to observe everything; `tenantId` is the captured tenant. The members taking `T::class.java` as first argument are equivalent.

The auto-configured operations resolver serves one store and refuses a tenant, so pass a tenant only once tenant routing is configured (see Route MongoDB by tenant).

## Observe JPA

Inject `JpaObservableQuery`. With no query argument the snapshot selects every entity of the type.

```kotlin
import io.cratis.arc.springdata.jpa.observe

@JvmStatic
fun undelivered(
    context: QueryContext,
    @FromServices queries: JpaObservableQuery
): Flow<List<ParcelView>> =
    queries.observe<ParcelView>(
        query = JpaSnapshotQuery { em ->
            em.createQuery(
                "select p from ParcelView p where p.delivered = false",
                ParcelView::class.java
            ).resultList
        },
        tenantId = context.tenantId
    )
```

`observeList`, `observeSingle`, `observeById<T>(id, tenantId)` and `observeShared<T>(scope, query, tenantId)` follow the MongoDB table, with a `JpaSnapshotQuery` in place of `Query`. A `JpaSnapshotQuery` receives a short-lived `EntityManager` and returns the complete list; use it for predicates, ordering and fetch joins.

JPA has no change feed. Publish after each successful write to the observed entity:

```kotlin
@Service
class ParcelDeliveries(
    private val parcels: ParcelViewRepository,
    private val changes: DatabaseChangePublisher
) {
    @Transactional
    fun markDelivered(id: String, tenantId: String?) {
        parcels.findById(id).ifPresent { parcels.save(it.copy(delivered = true)) }
        changes.publish(ParcelView::class.java, tenantId)
    }
}
```

- The entity class and tenant must equal what the observation was started with (`null` matches `null`).
- Inside a Spring transaction the notification is delivered after commit and dropped on rollback. Outside one it is delivered immediately, so publish only after the write is visible.
- Notifications are process-local and not replayed. Writes from another process are not seen; nothing polls.
- The tenant label filters notifications only. Snapshots always read through the query service's entity manager factory.
- `TransactionAwareDatabaseChangeNotifier.changesPublisher(entityType, tenantId)` exposes the notifications themselves (`DatabaseChange` with `entityType` and `tenantId`) as a `java.util.concurrent.Flow.Publisher`; `DatabaseChangeNotifier.changes(entityType, tenantId)` is the flow form.

## Sharing, publishers and callbacks

Flows are cold: each collector reads the initial snapshot, owns its subscription and releases it on cancellation.

- `observeShared(scope, …)` shares one upstream in the given `CoroutineScope` while subscribers exist and replays the latest snapshot to newcomers. Use an application-owned scope, not a request scope.
- `observePublisher(type, query, tenantId)` on either query service returns a demand-aware `java.util.concurrent.Flow.Publisher<List<T>>`.
- `observe(type, query, tenantId) { snapshot -> … }` takes a `Consumer<List<T>>` and returns an `AutoCloseable`; close it to stop.

## Observation options

Declare a bean of the options type to replace the defaults.

```kotlin
@Bean
fun jpaObservationOptions() = JpaObservationOptions(coalesceWindow = Duration.ofMillis(100))

@Bean
fun mongoObservationOptions() = MongoObservationOptions(maximumReconnectDelay = Duration.ofSeconds(10))
```

| Option | Meaning | Constraint |
| --- | --- | --- |
| `JpaObservationOptions.coalesceWindow` | Quiet time before a burst of notifications triggers one re-read. | Not negative. |
| `JpaObservationOptions.bufferCapacity` | Pending notifications kept; the oldest is replaced when full. | Positive. |
| `MongoObservationOptions.initialReconnectDelay` | First wait after a broken stream; doubles on each failure. | Positive. |
| `MongoObservationOptions.maximumReconnectDelay` | Cap for the doubling. | At least the initial delay. |
| `MongoObservationOptions.cursorAwaitTime` | Longest server wait per cursor read. | Positive. |
| `MongoObservationOptions.bufferCapacity` | Changes queued between reader and collector; zero means direct handoff. | Not negative. |

## Route JPA by tenant

Without a resolver bean, a single-`EntityManagerFactory` application gets a fixed unit that serves only requests with no tenant and no namespace. For tenant-routed current state, declare one `JpaPersistenceUnitResolver`.

```kotlin
@Bean
fun persistenceUnits(tenantStores: TenantStores): JpaPersistenceUnitResolver =
    object : JpaPersistenceUnitResolver {
        override fun readModelTypes(): Set<Class<*>> = setOf(ParcelView::class.java)

        override fun resolve(tenantId: String?, tenantNamespace: String?): JpaPersistenceUnit? {
            val store = tenantStores.find(tenantId) ?: return null
            return JpaPersistenceUnit.builder(store.entityManagerFactory)
                .tenant(tenantId!!, tenantNamespace)
                .transactionManager(store.transactionManager)
                .build()
        }
    }
```

- `readModelTypes()` is the exact set of `@ReadModel` entities the resolver serves.
- The returned unit's tenant and namespace must equal the requested ones, and its `readModelTypes` must contain the requested type; otherwise the lookup fails. Returning `null` also fails the lookup — an unknown tenant never reaches another store.
- `JpaPersistenceUnit.fixed(entityManagerFactory)` and `fixed(entityManagerFactory, transactionManager)` build an uncertified single-store unit. A transaction manager must use the same `EntityManagerFactory` instance; `transactionManager(…)` on the builder is optional.
- Build units once per tenant and reuse them rather than per call.
- With `cratis.arc.tenancy.required=true` the application must supply this resolver, it must claim every mapped `@ReadModel` entity, and commands without a tenant are rejected.
- Injected repositories and `JpaObservableQuery` are not routed by this resolver.

## Route MongoDB by tenant

Declare exactly one `TenantAwareMongoOperationsResolver`. Its lambda receives a non-null `String`, so use it directly as a string-keyed directory key. It then backs current state, observations and change streams.

```kotlin
@Bean
fun tenantMongo(tenantStores: TenantStores) = TenantAwareMongoOperationsResolver { tenantId ->
    val operations = tenantStores.mongoFor(tenantId)
        ?: throw IllegalArgumentException("Unknown tenant '$tenantId'")
    TenantMongoOperations(tenantId, operations)
}
```

- `TenantMongoOperations(tenantId, operations)` certifies the exact tenant; Arc rejects a certificate for a different tenant and does not retry against a default database.
- Throw for an unknown tenant.
- Once this resolver exists, current-state lookups and observations need a tenant; without it only the fixed store exists and supplying a tenant fails.
- `MongoOperationsResolver { tenantId -> … }` is the lower-level contract observations use (`tenantId` is `String?`). Implement it directly only for an uncertified custom arrangement; it must never consult thread-local request state.
- With `cratis.arc.tenancy.required=true` startup fails unless the single tenant-aware resolver backs current state, snapshots and change streams and no other operations resolver is present.

## Tenant-bound MongoDB access

With a tenant-aware resolver configured, inject the auto-configured `TenantContextMongoAccess`. It resolves the tenant on every call, never at construction.

```kotlin
@Command
data class ArchiveParcel(val id: String) {
    suspend fun handle(@FromServices access: TenantContextMongoAccess) {
        access.operations().remove(Query.query(Criteria.where("_id").`is`(id)), ParcelView::class.java)
    }
}
```

In the trusted caller, use the tenant already admitted into the host’s execution options, not an identifier supplied by the command:

```kotlin
import io.cratis.arc.commands.CommandExecutionOptions
import io.cratis.arc.commands.CommandPipeline
import io.cratis.arc.tenancy.TenantId
import io.cratis.arc.tenancy.withTenant

suspend fun dispatch(pipeline: CommandPipeline, command: ArchiveParcel, options: CommandExecutionOptions) =
    withTenant(TenantId(requireNotNull(options.tenantId))) { pipeline.execute(command, options) }
```

| Call | Tenant comes from |
| --- | --- |
| `operations(tenantId)` / `collection(tenantId, type)` | The explicit `TenantId`. |
| `suspend operations()` / `suspend collection(type)` | The coroutine's ambient tenant (`withTenant`). |
| `operationsForCurrentTenant()` / `collectionForCurrentTenant(type)` | The blocking bridge's ambient tenant; for non-coroutine threads. |

- The command pipeline does not open the ambient scope for you: open `withTenant` or pass the tenant explicitly. With no tenant the call throws `IllegalStateException`.
- `operations…` returns mapped `MongoOperations` that honour `@Document`. `collection…` returns a native `MongoCollection<T>` named by the naming policy; choose it only when you deliberately need the driver.
- For a deliberate default on non-tenanted paths, declare your own bean: `TenantContextMongoAccess(resolver, namingPolicy, TenantId.DEFAULT)`. This fills a missing tenant only; it does not rescue a tenant the resolver rejected.

## Naming policy

Native collection access names the collection through `io.cratis.fundamentals.serialization.NamingPolicy` (`getReadModelName(type)`, `getPropertyName(name)`). The default is `io.cratis.fundamentals.serialization.DefaultNamingPolicy`, which pluralizes the read-model name. Declare a bean to change it:

```kotlin
@Bean
fun namingPolicy(): NamingPolicy = DefaultNamingPolicy(false) // keep singular names
```

Use the Fundamentals types; the Arc types of the same names are deprecated. Mapped operations ignore this policy and follow `@Document`.

- `CamelCaseNamingPolicy` (same package) pluralizes and camel-cases the collection name: `ParkingPermit` is stored in `parkingPermits`. Pass `false` to skip pluralization.
- With the Chronicle integration next to the MongoDB integration, the same policy names the collection Chronicle projects each read model into, so projections write where Arc reads without configuration. The read model identifier is unaffected. An application that builds its own `ChronicleOptions` bean must pass the policy itself with `withReadModelNamingPolicy`.
- Renaming does not move data. After a policy change, replay the projection (or migrate the documents) and remove the old collection yourself.
- The policy is called on every lookup: keep `getReadModelName` cheap and deterministic.

## Store concepts

Arc registers no persistence converters. Define one concrete, stateless mapping per concept before any template, repository or tenant unit is created.

JPA ordinary attribute — an `AttributeConverter` applied with `@Convert`:

```kotlin
data class Destination(private val scalar: String) : ConceptAs<String> {
    override fun value(): String = scalar
}

@Converter(autoApply = false)
class DestinationConverter : AttributeConverter<Destination, String> {
    override fun convertToDatabaseColumn(attribute: Destination?): String? = attribute?.value()
    override fun convertToEntityAttribute(dbData: String?): Destination? = dbData?.let(::Destination)
}
```

JPA concept identifier — a one-column `@Embeddable` used as `@EmbeddedId`, with the repository keyed by the concept (`JpaRepository<ParcelRow, ParcelId>`):

```kotlin
@Embeddable
data class ParcelId(var scalar: UUID = UUID(0, 0)) : ConceptAs<UUID>, Serializable {
    override fun value(): UUID = scalar
}

@Entity
@ReadModel
open class ParcelRow(
    @field:EmbeddedId
    @field:AttributeOverride(name = "scalar", column = Column(name = "parcel_id"))
    open var id: ParcelId = ParcelId()
) {
    @field:Convert(converter = DestinationConverter::class)
    open var destination: Destination? = null
}
```

MongoDB — a reading and a writing Spring `Converter` per concept, all registered in one `MongoCustomConversions` bean:

```kotlin
@WritingConverter
class DestinationWrite : Converter<Destination, String> {
    override fun convert(source: Destination): String = source.value()
}

@ReadingConverter
class DestinationRead : Converter<String, Destination> {
    override fun convert(source: String): Destination = Destination(source)
}

@Bean
fun mongoCustomConversions() = MongoCustomConversions.create { adapter ->
    adapter.registerConverter(DestinationWrite())
    adapter.registerConverter(DestinationRead())
}
```

- A bare `Converter` bean is not enough; it must be in `MongoCustomConversions`. A template built by hand needs the same conversions on both its mapping context and its converter before the template is created.
- Do not write one erased converter for all `ConceptAs` types.
- For a string concept identifier use `@MongoId(FieldType.STRING)` so a 24-hex value stays a string; UUID and long concept identifiers use `@Id`. Set the client's UUID representation to standard.
- Converters are skipped for `null`. Add `@field:Field(write = Field.Write.ALWAYS)` when a null concept must be stored as explicit null rather than omitted.
- A loaded MongoDB document has no dirty tracking; save it explicitly.

## Command transactions

Off by default. Enable per store:

```yaml
cratis:
  arc:
    spring-data:
      jpa:
        command-transactions-enabled: true
      mongodb:
        command-transactions-enabled: true
```

- JPA: requires the auto-configured fixed unit and a single `JpaTransactionManager` using the same `EntityManagerFactory`; otherwise startup fails.
- MongoDB: requires the auto-configured fixed resolver, a `MongoTemplate` and exactly one `MongoTransactionManager` sharing its database factory; otherwise startup fails.
- Tenant-routed stores are never enrolled.
- The scope is bound to the thread that opened it. Do the handler's persistence work without suspending or switching dispatcher.
- A successful final command result commits; a failed one rolls back.
- Enabling a transaction does not publish JPA change notifications; publish them yourself.

## Replaceable beans

Declaring a bean of one of these types replaces the auto-configured one.

| Type | Replace to |
| --- | --- |
| `JpaObservationOptions`, `MongoObservationOptions` | Tune observations. |
| `DatabaseChangeNotifier` | Feed JPA observations from a database-native or cross-process source (`changes(entityType, tenantId)` returns a flow of `DatabaseChange`). Expose a matching `DatabaseChangePublisher` if local writes still publish. |
| `JpaObservableQuery`, `MongoObservableQuery` | Bind observations to a specific entity manager factory or resolver. |
| `MongoChangeStreamSource` | Open change cursors differently: `open(documentType, tenantId, resumeToken)` returns a `MongoChangeStreamCursor` whose `next()` yields a `MongoChange` or `null` when the wait elapsed. |
| `MongoChangeStreamWatcher` | Replace reconnecting behaviour: `watch(documentType, tenantId, documentKey)` returns a cold flow of `MongoChange`. |
| `JpaPersistenceUnitResolver`, `TenantAwareMongoOperationsResolver`, `MongoOperationsResolver` | Route stores. |
| `TenantContextMongoAccess`, `NamingPolicy` | Change fallback tenant or native naming. |

`MongoChange` carries `operation` (`INSERT`, `UPDATE`, `REPLACE`, `DELETE`, `INVALIDATE`), `collectionName`, `tenantId`, `documentKey` and `resumeToken`.

By default the auto-configuration wraps every `MongoDatabaseFactory` bean so rehearsal and branch reads see their read-model overlays; a bean named `arcMongoReadModelOverlays` replaces that wrapping (for example with one that wraps nothing). Wrap a factory you build yourself, such as one per tenant, with `MongoReadModelOverlays.wrap(factory)`; an unwrapped factory reads production only.

## Not supported in this SDK

- Tenant-routed JPA observations and repositories — `JpaObservableQuery` reads one entity manager factory. Read tenant data through contextual current state, or build your own tenant-selected query service.
- Automatic JPA change detection — publish through `DatabaseChangePublisher` or replace the notifier.
- Coroutine-safe command transactions — keep transactional handler work on one thread, or manage transactions in your own service.
- Automatic concept converters — define them per concept as above.

## Common mistakes

- Converting the resolver’s string key as if it were a `TenantId`.
- Capturing tenant-specific operations at construction instead of resolving them in the command.
