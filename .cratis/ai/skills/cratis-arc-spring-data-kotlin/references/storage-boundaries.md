<!-- cratis-ai-managed: skills/cratis-arc-spring-data-kotlin/references/storage-boundaries.md -->
# Choose isolated stores or opt into command transactions

## Tenant-bound storage and concepts

Resolve/authenticate the tenant using `cratis-arc-identity-and-tenancy-kotlin`
first. Then select certified isolated stores:

- JPA: an application `JpaPersistenceUnitResolver` returns a `JpaPersistenceUnit`
  certified for the requested tenant/namespace and mapped type.
- Mongo: a `TenantAwareMongoOperationsResolver` returns `TenantMongoOperations`
  for the exact tenant. Unknown tenants throw; mismatched certificates fail,
  never fall back to a default database.
- `TenantContextMongoAccess.operations()` resolves the ambient tenant on **each
  call**, not at construction. Establish `withTenant` explicitly; the command
  pipeline does not create this ambient scope for you. The auto-configured access has no fallback tenant.

Plain injected repositories are not automatically routed by tenant. Native
collection access uses Arc's `NamingPolicy`, while Spring Data operations respect
`@Document`; choose deliberately. When changing a Chronicle projection’s collection name, verify that the projection writes to the same collection the Spring Data query reads.

Concept persistence needs store-specific converters: JPA attribute converters
(or embedded ids for composite identity), Mongo concrete scalar read/write pairs.
Do not persist a generic `ConceptAs` wrapper as an arbitrary object or assume a
JSON converter also handles BSON/JPA. Use the Arc Kotlin guides “Map JPA concepts” and “Map MongoDB concepts”
for identifier mapping and converter registration.

## Transactions are explicit, thread-bound opt-ins

`cratis.arc.spring-data.jpa.command-transactions-enabled` and
`cratis.arc.spring-data.mongodb.command-transactions-enabled` default to false.
Enable only for a verified fixed store and identity-aligned transaction manager.
Dynamic tenant stores are not auto-enrolled. Even enabled, command persistence
must not suspend or switch threads: imperative Spring transactions are not
coroutine-safe. They commit only a successful final `CommandResult` and roll
back failures when completing on the opening thread.

There is **no distributed transaction** across JPA, MongoDB and Chronicle.
Chronicle completion follows local scopes, but a local store may already commit
before another store or Chronicle fails. Define reconciliation for partial or
indeterminate outcomes rather than claiming atomic cross-store success.
