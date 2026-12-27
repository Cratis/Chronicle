<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/storage.md -->
# Storage

## Contents

- Choose a storage engine
- MongoDB-compatible services
- Resolve connections per tenant
- Database names
- Resolve shared database ownership
- PostgreSQL connection pools
- When the wrong store opens or writes are refused
- Preserve ownership during repair or removal
- Choose cluster membership
- Separate SQL schema and runtime identities
- Gate a MongoDB rollout on required indexes
- Cut over to a dedicated compliance key store
- Upgrade keys stored under earlier names

## Choose a storage engine

Set `storage.type` and `storage.connectionDetails` explicitly
(`Cratis__Chronicle__Storage__Type`, `Cratis__Chronicle__Storage__ConnectionDetails`).
Supply the connection string from a secret store. A production image has no
usable default; the full development image points at its bundled MongoDB.

| `storage.type` | Use when | `connectionDetails` shape |
| --- | --- | --- |
| `MongoDB` | Default choice; also the bundled development database | `mongodb://<host>:27017` to a **replica set**. A standalone server fails appends, which need transactions |
| `PostgreSql` | The platform standard is PostgreSQL | `Host=<host>;Port=5432;Database=<cluster-db>;Username=<user>;Password=<secret>` |
| `MsSql` | The platform standard is SQL Server or Azure SQL | `Server=<host>;Database=<cluster-db>;User Id=<user>;Password=<secret>` |
| `Sqlite` | One node with a file on a persistent volume | `Data Source=/data/chronicle.db` |
| `InMemory` | Throwaway tests; nothing survives a restart | none; ignored |

`Sqlite` and `InMemory` cannot form a multi-node cluster. Multi-node needs
`clustering.type` `MongoDB` with MongoDB storage or `Sql` with PostgreSQL or
SQL Server storage.

| Other setting | Default | Meaning |
| --- | --- | --- |
| `storage.databaseNamePrefix` | empty | Prefix on every MongoDB database name the kernel derives (not on a name from connection resolution), to share a server between environments. Decide it before the first start: changing it later selects different databases and moves no data. MongoDB only |
| `storage.systemDatabaseName` | `_system` | Name of the System event store's MongoDB databases. MongoDB only; same on every node |
| `storage.schema` | the user's default schema | SQL schema that holds the kernel's tables. PostgreSQL and SQL Server |
| `storage.createIfMissing` | `true` | Whether the kernel creates missing databases and schemas. Set `false` when the platform provisions them |
| `storage.schemaMode` | `Migrate` | `Verify` checks the schema at startup instead of migrating it |
| `storage.schemaAction` | `None` | `MigrateAndExit` or `VerifyAndExit` run a one-off schema job and exit. Never set on a serving node |
| `storage.connectionResolution` | unset | Resolve server, database, schema and identity per event store, namespace and purpose on a platform-managed database |

## MongoDB-compatible services

Use MongoDB itself, as a replica set. On a sharded cluster, never shard
Chronicle's own collections: the unique indexes that keep sequence numbers and
constraints unique do not hold across shards, and the kernel does not check.

A service that only speaks the MongoDB
API must at least implement **change streams** and **index collation**. Both
are required, and neither wire compatibility nor having both proves that the
service can run the kernel. DocumentDB is not
supported: its open-source build lacks both, and the managed Azure DocumentDB
service is untested. Prove any service on a non-production endpoint before
choosing it.

With MongoDB storage the kernel probes both features once at startup:

| Probe outcome | Kernel behaviour |
| --- | --- |
| The service answers that a feature is not supported | Startup stops with a message naming the missing features |
| The probe fails for permissions, connectivity, a timeout or a standalone server | A warning, and startup continues. That is not a pass; a standalone server still cannot run the kernel |

- With `storage.schemaMode` `Migrate`, the collation probe creates and drops
  a temporary collection in the System database, named
  `chronicle_capability_probe_` followed by a generated identifier. When
  cleanup fails the kernel warns. A later probe removes leftovers more than a
  day old by itself. Do not drop collections on the prefix alone: another
  kernel starting against the same database may be using one right now. Drop
  one by hand only after confirming it is stale, with no kernel starting.
- With `Verify`, the probe only reads. A service can accept collation on a
  read and reject it when creating an index, so a passing probe does not prove
  index collation.

## Resolve connections per tenant

Use `storage.connectionResolution` only when a platform decides where each
tenant's database lives. Without it, `connectionDetails` serves everything.
The kernel then asks, for every database it opens, where to connect and as
whom; whatever the answer leaves out keeps the kernel's default.

| Setting | Meaning |
| --- | --- |
| `connection.resolver`, `identity.resolver` | Two slots of the same shape: `connection` decides where to connect, `identity` who connects. `Default` (no change), `Template` or `Http`. `Custom` needs a kernel hosted in your own process |
| `<slot>.template` | `connectionString`, `database`, `schema`: fixed replacements; omitted parts keep their configured values |
| `<slot>.http.endpoint`, `headers`, `timeout` | REST endpoint the kernel posts to (timeout 10 seconds). `200` answers the parts it decides, `204` keeps the default, anything else fails the connection |
| `<slot>.http.authentication.type` | `None`, `ClientCredentials` (needs `tokenEndpoint`, `clientId`, `clientSecret`; optional `scope`) or `AzureCredential` (needs `scope`; `credential` is `ManagedIdentity`, `WorkloadIdentity` or `Default`) |
| `cacheDuration` | How long an answer without an expiry is reused (5 minutes); zero resolves for every connection |

The request states `storage` (`SqlServer`, `PostgreSql`, `Sqlite`, `MongoDB`,
`Neo4j`), `purpose` (`Runtime`, or `Schema` for creating and migrating) and a
`scope` with `kind` (`cluster`, `eventStore`, `namespace`, `readModels`),
`eventStore` and `namespace`. The answer may carry `connectionString`,
`database`, `schema`, `identity` (`userName` and `password`, or `accessToken`)
and `expiresAt`. There is no tenant field: the namespace identifies the
tenant. The cluster database always uses `connectionDetails`; only identity
and schema are resolved for it. A resolved database is used as named and gets
no permanent binding.

## Database names

The kernel keeps event stores, namespaces and read models in separate
databases. On PostgreSQL and SQL Server the database named in the connection
string is the cluster database and supplies the prefix:

| Holds | Database name |
| --- | --- |
| Event store metadata | `<cluster>+es+<store>` |
| Events and observer state of a namespace, including `Default` | `<cluster>+es+<store>+<namespace>` |
| Read models of the `Default` namespace | `<cluster>+<store>` |
| Read models of a named namespace | `<cluster>+<store>+<namespace>` |

A name too long for the engine is shortened with a hash suffix and recorded;
the binding is permanent, so adding a namespace never moves an existing
database. The database user therefore needs the right to create databases
unless `createIfMissing` is `false` and the platform creates them.

On MongoDB the kernel derives these names, with `storage.databaseNamePrefix`
in front of each. A database name returned by connection resolution is used
as is, without the prefix; grant that name. Some access ignores the resolver
and always uses `storage.connectionDetails` with the prefixed derived name:
jobs use the namespace database, and Orleans reminders and MongoDB cluster
membership use `chronicle+main`. When a resolver redirects storage, grant
those databases on the configured connection as well.

| Holds | Database name |
| --- | --- |
| Cluster state, membership and reminders | `chronicle+main` |
| Event store state shared by its namespaces | `<store>+es` |
| Events, observer state, jobs and constraints of a namespace | `<store>+es+<namespace>` |
| Read models of the `Default` namespace | `<store>` |
| Read models of a named namespace | `<store>+<namespace>` |
| Global confidentiality keys, only when encryption keys use global scope | `!chronicle-encrypted!+es+!chronicle-encrypted!` |

The kernel's own System event store uses three databases. Their derived
default names come from `storage.systemDatabaseName` (default `_system`):
`_system`, `_system+es` and `_system+es+Default`, each with the prefix;
connection resolution can replace them, and then you grant the resolved names.
A credential limited to the application's databases fails at startup with
`not authorized on _system` (or the System name in use). On a server shared with others, grant
`readWrite` on every database above under its actual names: the cluster
database, all three System databases, every store and namespace database, and
the global confidentiality-key database when it applies. MongoDB cannot grant by name prefix, so add the grants for a new event store or
namespace before creating it. On a server dedicated to Chronicle, grant
`readWriteAnyDatabase` instead; it covers new databases automatically. With
either role, removing a namespace also needs `dropDatabase` (for example
`dbAdmin` on that database): neither `readWrite` nor `readWriteAnyDatabase`
includes it.

## Resolve shared database ownership

The bindings live in the cluster database's `DatabaseNames` table: `Kind`
(`0` cluster, `1` event store, `2` namespace, `3` read models), `EventStore`,
`Namespace` (`Default` stored explicitly, also for event store rows) and a
unique `PhysicalName`. When one existing database could belong to several
identities, for example two long names shortened onto the same database, the
clear owner keeps it: an event store over its own namespaces and read models,
default-namespace read models over named-namespace ones. Another identity gets
its own hashed database, with a warning, only if the shared database holds no
data of its kind. Otherwise the kernel fails with `DatabaseOwnershipUnresolved`,
naming the identity, the shared database and the competing claimants.

Do not delete migration history or restart repeatedly: that can strand event
history in the old database while new writes go elsewhere. Instead:

1. Stop every kernel using this cluster database. Back up the cluster database
   and the shared database.
2. Identify the reported identity's tables and rows. Event store metadata,
   namespace data (events, constraints, observer state, jobs) and read models
   have different owners. If two identities' rows are mixed in one table,
   separate them using verified business identity; never copy another
   identity's data.
3. Create a separate target database on the same server, with the kernel's
   permissions and an unused name within the engine's limit (63 UTF-8 bytes on
   PostgreSQL, 128 UTF-16 code units on SQL Server).
4. Copy the identity's tables, data, indexes, constraints and dependencies,
   and only its `__EFMigrationsHistory` rows: a namespace owns the rows
   starting with `NS-` or `Cratis-Orleans-Jobs-`, the event store every other
   row. Read-model databases normally have none. Keep the original database
   until recovery is verified.
5. Insert the identity's binding; never update an existing one. A unique
   violation is a conflict to investigate, not a row to overwrite. For an
   illustrative namespace `TenantA` of store `Orders` on PostgreSQL:
   `INSERT INTO "DatabaseNames" ("Kind", "EventStore", "Namespace", "PhysicalName") VALUES (2, 'Orders', 'TenantA', 'orders_tenant_a_recovered');`
   On SQL Server, quote with `[...]` and use `N'...'` literals.
6. Restart the kernels; an inserted binding is always honored. Confirm
   migrations complete and the identity's events, jobs and read models are
   reachable before retiring the original data.

## PostgreSQL connection pools

The kernel keeps one pool per database it uses, so idle connections add up
across event stores and namespaces.

| Setting | Default | Change it when |
| --- | --- | --- |
| `storage.postgreSqlPooling.maxPoolSize` | 20 | Lower with many stores or namespaces; raise for a namespace with many active observers or heavy replays |
| `storage.postgreSqlPooling.connectionIdleLifetimeSeconds` | 15 | Idle connections should close sooner or later |
| `storage.postgreSqlPooling.connectionPruningIntervalSeconds` | 5 | Must be above zero and no greater than the idle lifetime |

Peak connections are roughly the number of databases times `maxPoolSize`, per
kernel node; keep the server's `max_connections` above that. Pool keys in the
connection string win over these settings. They apply to PostgreSQL only.

## When the wrong store opens or writes are refused

Start with the intended cluster, provider, logical storage identity and namespace. Resolve the kernel's own settings in order: built-in defaults, `chronicle.json` beside the kernel executable, then `Cratis__Chronicle__…` environment overrides. That is the kernel loader's order, not a rule about arbitrary .NET host configuration. The application client is configured separately. Its `DefaultSinkTypeId` selects a read-model sink type; it does not select the kernel's event database. For a per-model destination, see “Choose a sink” in the C# reference of `cratis-chronicle-project-view`.

If a store looks empty after credential rotation, check secret mounts, file permissions, provider resolution and logical storage identity before looking for missing events. Do not derive identity from the rotating credential, fall back to another database, or report a temporary lookup failure as “not found.” Retry a transient lookup against the intended store. For a Workbench sign-in problem, first establish that its listener is reachable; a refused connection is not a rejected password. For a slow subscriber, check whether an individual request timed out or the observer is actually quarantined.

## Preserve ownership during repair or removal

Where one writer holds a lease, verify that the old writer can no longer write after losing ownership. Do not clear a fence to make startup succeed. Treat conflicting SQL schema or index ownership as a migration: identify the owner and expected schema before changing either. An append returning `ConstraintIndexUnavailable` during an index rebuild wrote nothing. Wait for the index and retry the unchanged append, not one with its constraint removed. This is not a business collision.

Namespace removal is destructive. Obtain separate approval for the exact store and non-default namespace, stop its clients, and inventory provider-owned data and independent copies first. The client's namespace-removal operation (see your language reference) cannot remove the default namespace; verify the storage engine supports removal. Do not substitute a database reset if it does not. A successful removal is not evidence of erasure from backups, external sinks or exports.

MongoDB drops the namespace database; SQL and in-memory providers retain namespace data. Application-owned read-model databases are not dropped and require separately authorized cleanup. A reconnecting client releases the removed namespace when the kernel confirms it is absent; explicitly using it again can recreate it. Stop or reroute writers. Verify in a disposable namespace with a matching provider and client across restart and reconnect, and report retained data separately from removed registration.

## Choose cluster membership

For multiple active nodes, use `clustering.type: Sql` with PostgreSQL or SQL Server, or `MongoDB` with MongoDB storage. Share the cluster database, `clusterId`, `serviceId` and compatible certificates across nodes. Make silo ports reachable between nodes only; applications connect on the client port, never through the gateway. `Sql` with SQLite or non-SQL storage fails at startup; sharing a database under `Localhost` does not form a cluster.

## Separate SQL schema and runtime identities

Run `--migrate-only` (`Cratis__Chronicle__Storage__SchemaAction=MigrateAndExit`) with the schema-owner identity before starting runtime nodes. Pre-provision new destinations with repeatable `--event-store` and `--namespace` flags before routing writes; supplied namespaces apply to each explicitly supplied store. Probe with the runtime identity using `--verify-schema` (`VerifyAndExit`) without applying changes. Run normal replicas with `Cratis__Chronicle__Storage__SchemaMode=Verify` and without a schema action. Verify prevents versioned migrations but is not a blanket DDL prohibition for dynamically shaped tables.

Require exit code `0` from both actions before rolling out. SQL action exit codes: `0` success, `2` schema not current, `3` schema lock timeout, `4` invalid configuration or forbidden database creation, `1` unexpected failure. In-memory actions are no-ops.

## Gate a MongoDB rollout on required indexes

Run `--verify-schema` with the MongoDB configuration and the same explicit `--event-store` and `--namespace` scopes used for provisioning. This one-shot check lists collections and indexes without creating anything or starting the kernel. Require exit `0` before deploying when those indexes are required; exit `2` means indexes are missing, obsolete or incompatible. This checks MongoDB indexes, not SQL schema. MongoDB startup `SchemaMode=Verify` only warns and does not prevent lazy index creation; use the one-shot check for a deployment gate.

## Cut over to a dedicated compliance key store

Encryption keys for personal data live in the main storage unless `compliance.encryption.storage` names a dedicated key store:

| `compliance.encryption.storage.type` | `connectionDetails` | Credentials |
| --- | --- | --- |
| `vault` (HashiCorp Vault) | The Vault address, such as `https://vault.internal.example:8200` | Token from the `VAULT_TOKEN` environment variable; the kernel fails without it. Keys go to the `secret` KV v2 mount |
| `azure-key-vault` | The vault URI, such as `https://example-keys.vault.azure.net/` | The kernel's ambient Azure identity (managed or workload identity). It needs Get, List, Set, Delete and Purge on secrets, and may list deleted secrets |

The environment form is `Cratis__Chronicle__Compliance__Encryption__Storage__Type` and `__ConnectionDetails`.

Set `compliance.encryption.migrateFromDefaultStorage` before enabling the dedicated store. Chronicle then serves existing keys from the default store if necessary and migrates them on read. Without it, empty released fields can look like successful erasure. In an isolated rehearsal, release a synthetic subject before and after the switch and confirm it still decrypts. Then erase that subject and confirm release withholds the protected value. Keep the fallback until you verify that the dedicated store holds every key, including those for subjects never read during the rollout. Retiring the old store is a separate cleanup decision.

For Azure Key Vault, grant the Chronicle identity purge permission and use a vault without purge protection. Every key revision must be purged, not just soft-deleted. Treat a refused or incomplete purge as unfinished erasure.

## Upgrade keys stored under earlier names

Applies only when the compliance key store is HashiCorp Vault or Azure Key
Vault. An earlier kernel release may have stored a key under a name the
current release does not use. Where such a name cannot be tied to one
address, the kernel refuses to read, create, save or rotate that key rather
than guess, and logs a count of such keys at startup. Such a name does not
by itself stop an erasure from being recorded; a key store whose layout
conflicts or cannot be verified does.

Run the kernel image with one of these options instead of starting it. Each
prints counts only, never names or key material, and exits.

| Option | Does | Exit codes |
| --- | --- | --- |
| `--verify-encryption-keys` | Counts what is stored under earlier names; changes nothing | `0` nothing under earlier names still needs the upgrade (originals already copied, verified and kept may remain), `2` keys, erasure records or entries that cannot be tied to one address still need attention, `4` the key store could not be inspected, or its layout conflicts or could not be verified |
| `--migrate-encryption-keys` | Copies those keys to their current names, verifies each copy, and keeps the originals | `0` everything copied and verified, `2` entries left for review, `4` layout conflict and nothing done, `5` a copy failed or the run stopped (run it again), `6` another migration holds the lock |
| `--migrate-encryption-keys --dry-run` | Counts what would be copied; writes nothing | `2` when something would be copied |
| `--migrate-encryption-keys --remove-migrated-legacy-keys` | Also removes originals whose copies are verified; removes nothing when any copy failed or conflicts | as for the migration |

`--dry-run` and `--remove-migrated-legacy-keys` cannot be combined with each
other, and none of these options combine with the schema options.

1. Prove the run on a restored copy of the key store first.
2. Stop every kernel node, of every release, and every other writer of keys
   or erasures. The migration is not safe against concurrent writers.
3. Run `--verify-encryption-keys`; exit `2` means there is work to do.
4. Run the dry run, then `--migrate-encryption-keys`. The migration is safe
   to run again and resumes where it stopped.
5. Start the nodes only after `--verify-encryption-keys` exits `0`.
6. Keeping the originals preserves the keys as they were before the
   migration, nothing more. Keys and erasures written afterwards exist only
   under the current names, so do not treat the originals as a way back to an
   earlier release once the nodes have written again.
7. To remove them later, stop every node and every other writer of keys or
   erasures again, run the migration with `--remove-migrated-legacy-keys`,
   and start the nodes only after `--verify-encryption-keys` exits `0`.
   Removal is never safe while anything writes.

- **Azure Key Vault:** earlier names do not reveal their event store and
  namespace. List each affected pair, spelled exactly, under
  `compliance.encryption.legacyKeyScopes` (`eventStore`, `namespace`).
  Entries outside the listed scopes are reported as unresolved and left
  alone. Removal deletes the earlier secrets and purges them when the vault
  allows it; without purge permission, or with purge protection, they stay
  recoverable and the report counts them. Deleted is not purged.
- **HashiCorp Vault:** a migration that crashes leaves its lock behind and
  the next run exits `6`. Confirm that no migration is running before removing
  the lock.
- `compliance.encryption.legacyKeyHandling`: `Warn` (default) logs the counts
  and starts while keys still need the upgrade. `Refuse` inspects the whole
  key store at every start, which is slower on a large one, and exits with
  code 2 while a key still needs the upgrade. Under either value a start
  exits with code 4 when the key store cannot be inspected or its layout
  conflicts or cannot be verified.
- Removing an original is not erasure of a person's key. HashiCorp Vault
  soft-deletes only the version that was copied. Azure Key Vault deletes the
  secret and purges it when the vault allows; the report counts the ones the
  vault still holds as recoverable.
