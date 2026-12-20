<!-- cratis-ai-managed: skills/cratis-arc-migrate-relational-schema/references/kotlin.md -->
# Migrate a relational schema in Kotlin

Arc's relational integration is `io.cratis:arc-spring-data-jpa`: it reads and observes through the host's Spring-managed entity manager and persistence unit. It has no migration engine and never creates or alters tables. The host owns the schema.

- Change the JPA entity mapping (`@Entity`, `@Table`, `@Column`, any `AttributeConverter` for a concept) and write the matching migration with the migration tool the host already uses. Follow the default path and ordering in the skill; a new column on an existing table is nullable in both the entity and the migration.
- Do not rely on the persistence provider's automatic schema update for a deployed table: it produces no reviewed script, no history to check per tenant database and no rollback.
- Apply the migration from deployment with a migration identity, before starting code that maps the column. For tenant databases behind a persistence-unit resolver, apply and verify in each database.
- Verify from a fresh entity manager: read an existing row with a null value, write a value and read it back.

## Change notifications

Arc installs nothing in the database, and saving an entity does not refresh an observation. The built-in notifier is process-local: an open observation refreshes only when code calls `DatabaseChangePublisher.publish` with the observed entity class and the tenant ID the observation was started with (`null` matches `null`). Inside an active Spring transaction the change is published after commit and dropped on rollback; outside one it is published immediately, so call it only after the write succeeded.

```kotlin
@Transactional
fun recordDispatchNote(id: UUID, note: String) {
    deliveries.findById(id).orElseThrow().dispatchNote = note
    changes.publish(Delivery::class.java, null)
}
```

`deliveries` is the entity's repository and `changes` the injected `DatabaseChangePublisher`. Verify by opening the observation first, committing a write through this code from another request, and seeing the new snapshot arrive.

A migration, a backfill or a write from another process publishes nothing: open observations keep their old snapshot until the next published change or a new subscription. To observe changes from other processes, replace the `DatabaseChangeNotifier` bean with a database-native implementation (and expose a matching `DatabaseChangePublisher` for local writes); any triggers, channels or tables it needs are created by the host's migrations, like any other schema change. Observation setup: `cratis-arc-spring-data-kotlin`.

## Not supported in this SDK

- Provider-aware column helpers and generated JSON checks or indexes — declare explicit column types and constraints in the host's migrations.
- A schema-purpose connection selector — configure a separate migration data source or run the migration tool with its own credentials.
