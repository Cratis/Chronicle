<!-- cratis-ai-managed: skills/cratis-arc-connect-storage/references/kotlin.md -->
# Bind a Spring Data store in Kotlin

Choose the Spring integration for the writer's store. Names below are illustrative. Add `io.cratis:arc-spring-data-mongodb` or `io.cratis:arc-spring-data-jpa` to the Arc Spring Boot backend. Configure Spring Data itself: a Mongo URI selecting the writer's database (`spring.data.mongodb.uri`), or the JDBC driver, `spring.datasource.url` and datasource credentials for JPA. Supply secrets at deployment. Keep documents/entities and repositories in Spring's scan scope. Arc auto-configuration adapts Spring's beans; it does not provision the writer's data.

## MongoDB placement and mapping

For a single fixed store, inject `MongoOperations`. For tenant databases register a `TenantAwareMongoOperationsResolver` bean and inject `TenantContextMongoAccess`. For example, given a trusted deployment map of long-lived Spring templates:

```kotlin
@Bean
fun tenantStores(stores: Map<String, MongoOperations>) = TenantAwareMongoOperationsResolver { id ->
    TenantMongoOperations(id, stores.getValue(id))
}

@ReadModel
@Document(collection = "dock_status")
data class DockStatus(@Id val id: Long, val open: Boolean)

suspend fun load(access: TenantContextMongoAccess, id: Long): DockStatus? =
    access.operations().findById(id, DockStatus::class.java)
```

Map keys must actually name the tenants and each template must select its tenant's database. The resolver borrows operations, not a client per request. `operations()` takes the coroutine tenant; `operationsForCurrentTenant()` uses the blocking context. Both reject missing context unless a fallback was explicitly configured; don't configure one for required tenancy. `operations(tenantId)` bypasses ambient lookup: use only with an independently admitted ID. Returned binding ID must match. Turn on `cratis.arc.tenancy.required=true` for required tenancy.

`collection(DockStatus::class.java)` and its explicit-tenant and `collectionForCurrentTenant` variants return native typed driver collections. Unlike `operations().findById`, these use `NamingPolicy.getReadModelName`, **not** `@Document.collection`, and require driver codecs. The Fundamentals `io.cratis.fundamentals.serialization.DefaultNamingPolicy` pluralizes read-model names; declare a `NamingPolicy` bean of `DefaultNamingPolicy(false)` for unpluralized names or supply the writer's policy. Do not use the deprecated class of the same name in the Mongo integration package. `getPropertyName` is the policy's field-name operation, not an automatic remapping of Spring entities. For explicit native access use `ops.getCollection("dock_status")` for pipelines or indexes. Use Spring mapping for typed reads: `@Field("gate_open")` when the property name differs, and matching nested/derived-type mappings for existing records.

For a scalar concept, register both a writing converter (concept → scalar) and reading converter (scalar → concept) with the template's `MongoCustomConversions`, e.g. `MongoCustomConversions.create { it.registerConverter(DockCodeWrite()); it.registerConverter(DockCodeRead()) }`. Keep ID BSON types identical to the writer's. A manually built template must use the configured mapping converter; native driver reads do not use Spring conversions.

## Reads, paging and application-owned writes

```kotlin
val ops = access.operations()
val selection = Query.query(Criteria.where("open").`is`(true))
val one = ops.findOne(selection, DockStatus::class.java)
val total = ops.count(selection, DockStatus::class.java)
val pageable = MongoQueryRequestAdapter.toPageable(request)
val rows = ops.find(selection.with(pageable), DockStatus::class.java)
val result = MongoQueryPageAdapter.toQueryPage(PageImpl(rows, pageable, total))
```

Apply admitted row conditions to the selection before **both** reads. Validate sort fields and cap the page size first: the request adapters use zero-based pages, size zero means unpaged, and blank sort field means unsorted. `toSort(request)` applies sorting alone. For application-owned documents only, `ops.insert(record)` inserts, `ops.save(record)` replaces by identity, `ops.updateFirst(selection, Update().set("open", false), DockStatus::class.java)` patches the first match and `ops.remove(selection, DockStatus::class.java)` deletes matches. Do not mutate projection output. Command handlers get no storage transaction by default: `cratis.arc.spring-data.mongodb.command-transactions-enabled=true` or `cratis.arc.spring-data.jpa.command-transactions-enabled=true` opts in for the fixed store with its aligned transaction manager only (see the `cratis-arc-spring-data-kotlin` skill).

## Relational placement and reads

Map `@Entity @Table(name = "dock_status")` with a Jakarta `@Id` matching the physical key. Use the Kotlin JPA compiler support or provide JPA-compatible construction. Map scalar concepts with `AttributeConverter<DockCode, String>` and `@Convert(converter = DockCodeConverter::class)`; write the scalar and reconstruct the concept on read, preserving null. For compound identity use a mapped `@EmbeddedId`. Use a provider-specific mapping for a native JSON column.

In a fixed, already authorized database, given `interface Docks : JpaRepository<DockRow, Long>` with `fun findByOpen(open: Boolean, pageable: Pageable): Page<DockRow>`, read by key with `docks.findById(id)` or page in SQL:

```kotlin
val page = docks.findByOpen(true, JpaQueryRequestAdapter.toPageable(request))
val result = JpaQueryPageAdapter.toQueryPage(page)
```

`JpaQueryRequestAdapter.toSort(request)` selects only the sort; apply the same field and page limits as for Mongo. Ordinary repositories follow their configured persistence unit, not an Arc tenant argument.

## Command lookup

Mark mapped command dependencies `@ReadModel` and give them a mapped identifier matching the command key. `JpaReadModelForCommandResolver` claims declared ownership of its mapped `@ReadModel` entities; `MongoReadModelForCommandResolver` is a fallback used when no owning provider claims the type. For a fixed-store keyed handler the command-oriented adapters also expose `resolver.resolve(DockStatus::class.java, command)` (`MongoCommandReadModelResolver`, or `JpaCommandReadModelResolver` for an entity). No row means null; a missing/invalid key or mapping is not a not-found result.

For contextual JPA command lookup supply a `JpaPersistenceUnitResolver` bean. Implement `readModelTypes()` with the exact set of claimed mapped types and `resolve(tenantId, tenantNamespace)` by looking up the admitted pair in a trusted registry. Return null for unknown placement. For example, a configured entry is `JpaPersistenceUnit(factory, manager, tenantId, namespace)`; the certificate must match the requested context and `manager` must belong to `factory`. The unit discovers `@ReadModel` entities with one identifier from its metamodel. Never return an unqualified fixed unit in required-tenant mode. This resolver is **not** a general routing layer for repository reads or observation.

## Live snapshots

Inject the Boot-registered `MongoObservableQuery` (`io.cratis.arc.springdata.mongodb`, `mongo` below) or `JpaObservableQuery` (`io.cratis.arc.springdata.jpa`, `jpa` below) and import the reified extensions from the same package. For example, `mongo.observeList<DockStatus>(authorizedQuery.limit(100), admittedId)` emits complete bounded snapshots. Use a replica set or sharded deployment with change-stream permissions. Each cold collector watches its mapped collection and re-reads on changes; `MongoOperationsResolver` must resolve the supplied tenant without depending on the request thread. `MongoObservationOptions` sets `initialReconnectDelay` (100 ms), `maximumReconnectDelay` (30 s), `cursorAwaitTime` (500 ms) and `bufferCapacity` (1); reconnect uses the resume token when available.

For JPA, `jpa.observeById<DockRow>(id, admittedId)` refreshes on matching type/tenant announcements. The tenant label filters **notifications**, not SQL; bind the right factory and constrain the snapshot itself. Use `JpaSnapshotQuery { em -> ... }` for a bounded, authorized JPQL query instead of the default all-entities list. On the application write path call `publisher.publish(DockRow::class.java, admittedId)` inside the transaction. `TransactionAwareDatabaseChangeNotifier` deduplicates there and emits after commit, or immediately outside transaction synchronization. `JpaObservationOptions` defaults to a 25 ms coalescing window and buffer capacity 64. Supply a `DatabaseChangeNotifier` backed by external notifications for other writers; there is no implicit polling.

Both observers offer `observe`/`observeList` for lists, `observeSingle` for the first match, `observeById` for an ID (absence is not emitted by the single-result forms), and `observeShared(scope, …)` to share while subscribed and replay the latest snapshot. Mongo also accepts `Criteria` directly. Use `observePublisher` for a JDK Flow consumer or close the handle from callback `observe` to cancel. For multi-collection dependencies, explicitly watch each relevant source and rerun the same authorized query.

## Not supported in this SDK

- No Arc named Mongo sink directory, class-map/convention-pack system, direct-connection/pool/recovery or command-body logging switches. Bind the writer's actual destination, configure Spring mapping/driver settings where needed and avoid logging document contents.
- No built-in template/HTTP connection directory, separate rotating-identity cache/invalidation or runtime/schema purpose selector. Supply trusted operations or persistence units backed by deployment-managed credentials; use separate migration configuration.
- No Arc document row-release/decryption renderer or retained-row/byte, timeout, watcher/subscriber quota suite. Read protected data through its authorized owning service; enforce query and subscription limits in the application and driver.
- No Arc read-only context or portable SQL upsert helper. Enforce least privilege with database credentials; on the owning write path use Spring transactions and the provider's atomic upsert when required.
- No Arc Neo4j placement, scoped sessions, result mapper or Chronicle graph-view adapter. Query through the graph-owning service rather than assuming a Mongo/JPA binding can read it.
