---
name: cratis-arc-spring-data-kotlin
description: Use when a JVM (Kotlin or Java) Arc Spring application reads Spring Data JPA or MongoDB models in queries, supplies stored state to commands, returns storage-backed live queries, routes stores by tenant or enrols commands in store transactions. Not for non-JVM SDKs (use cratis-arc-connect-storage), event-derived projections (use cratis-chronicle-project-view) or the query transport itself (use cratis-arc-expose-query).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-arc-spring-data-kotlin/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Use Spring Data with Arc

## Contents

- When to use it
- How it behaves at runtime
- Default path: query the application's existing store
- Capability catalog
- Boundaries to design for
- Pitfalls
- Verify
- Related skills

Spring Data maps and stores the read model. Arc calls the model's queries and can supply its persisted state to commands. Neither mapping nor injecting a repository establishes an authorization policy, tenant boundary or live subscription.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

JVM only (Kotlin and Java); other SDKs use `cratis-arc-connect-storage`.

## When to use it

- The application already keeps current state in a relational store or MongoDB through Spring Data, and Arc queries or commands need that state.
- A query must return its result again whenever the stored data changes.
- Use `cratis-chronicle-project-view` instead when the state is derived from events; this skill then only applies to reading the collection that projection writes.
- Use `cratis-arc-expose-query` for how a query is declared, authorized and transported; this skill covers what the query reads from.

## How it behaves at runtime

- A repository is an ordinary Spring service. Arc obtains it from the application context when the query runs; it does not create it, configure its store or pick a store per tenant.
- Paging and sorting come from the captured query request, not from request scope or thread-local state.
- A command's stored state is looked up before the handler runs, using the command's key and the captured tenant, by whichever integration owns the model type.
- An observation delivers complete replacement snapshots: the current result first, then the result re-read after each relevant change. It is not a stream of row mutations, equal consecutive snapshots are suppressed, and bursts are combined, so not every write is visible as its own snapshot.
- Observations are cold: each subscriber starts its own subscription and cancelling it releases the underlying subscription or cursor.
- MongoDB learns of changes from change streams. JPA learns of changes only when the application publishes them in the same process; there is no polling and no cross-process notification.
- Commands are not enrolled in a store transaction unless explicitly enabled.

## Default path: query the application's existing store

1. Add `io.cratis:arc-spring-data-jpa` for a relational store or `io.cratis:arc-spring-data-mongodb` for documents. Each brings the corresponding Spring Data and Arc Spring Boot starters. Configure the store and repository discovery through Spring as usual.
2. Map the entity or document and its identifier, mark it as an Arc read model, and declare a model-bound query. Request the repository as a service and return its mapped results. Apply the application's authorization policy to the query.
3. Start with a one-shot query. Test it against the real store, including the identifier representation and the not-found case. If multiple tenants share the application, establish isolated store selection **before** exposing the query; plain repository injection does not route by tenant.

See Setup and Query a repository in your language reference.

## Capability catalog

### Queries and current state

- **Service injection** — mark a repository, repository fragment or query service with `FromServices` so Arc treats it as a dependency rather than caller input or current state.
- **Paging** — declare an exact non-null Spring Data `Pageable` parameter; Arc fills it from the captured request. Size zero means unpaged.
- **Sorting** — declare an exact non-null `Sort` parameter for request ordering; a blank field means unsorted.
- **Page results** — return the exact Spring Data `Page` when binding these parameters; Arc converts it to its own page result with the pre-page total. Do not return an already-paged plain collection.
- **Manual request and page adapters** — convert a query request to `Pageable`/`Sort`, or a `Page` to Arc's page result, by hand; only for hand-written query performers outside generated binding.
- **Query context** — declare the query context parameter to read the captured tenant and principal when the query must pass them on.
- **Contextual current state** — request a mapped read model as a command handler parameter. Arc resolves it before ordinary services using the command key and captured tenant. The key must already be the persistence identifier type; it is not coerced.
- **Ownership** — JPA declares ownership of its mapped read models; MongoDB is a fallback. Stronger claims win; ties at the winning strength fail startup.
- **Missing state** — request optional state when absence is meaningful; missing required state or a missing key yields one `dependencyUnavailable` validation result. Lookup exceptions are not absence.
- **Direct lookup** — the store-specific command read-model resolver looks a model up from a command explicitly. It has no tenant context and exists only for a fixed store; prefer contextual current state.

### Observations

- **Observe / observe list** — stream the complete matching list and re-read after each relevant change. Supply a JPA snapshot query, or a Mongo query or criterion, to observe a subset. An empty list means no matches.
- **Observe single** — emit the first matching item; absence produces no item. Use a list when disappearance must be visible.
- **Observe by ID** — watch one persistence identifier; Mongo also filters out changes to other documents.
- **Tenant argument** — every observation takes an optional tenant; pass the captured tenant explicitly. It is never read from ambient state.
- **Shared observation** — explicitly share one upstream among subscribers in an application-owned scope, replaying the latest snapshot while any subscriber remains.
- **Publisher** — a demand-aware publisher form for consumers that do not use coroutines; cancel the subscription when finished.
- **Callback** — subscribe with a list consumer; close the returned handle to stop.
- **JPA notifications** — after a successful write, publish the entity type and tenant through `DatabaseChangePublisher`. Inside a Spring transaction delivery waits for commit and is dropped on rollback; outside one it is immediate. The tenant label filters notifications only; it does not select storage.
- **JPA notifier replacement** — supply your own change notifier (and matching publisher) when changes come from another process or the database itself.
- **JPA change publisher bridge** — read the notifier's change notifications as a demand-aware publisher when a non-coroutine component must react to them.
- **JPA coalescing window** — the delay for combining bursts of notifications before re-reading.
- **JPA buffer capacity** — bound on pending notifications; when full the oldest is replaced.
- **Mongo change streams** — require a replica set or sharded cluster. Insert, update, replace, delete and invalidate trigger a re-read, so rows leaving a filter disappear from the list.
- **Mongo change source** — replace how the change cursor is opened, read and closed when changes come from a different source. Changes carry operation, collection, tenant, document key and resume token.
- **Mongo watcher** — replace the component that watches a mapped type, tenant and optional key. The built-in one reconnects from the last resume token with capped exponential backoff and clears the token on invalidation.
- **Initial reconnect delay** — the first wait before retrying a broken stream.
- **Maximum reconnect delay** — the cap on retry backoff during an outage.
- **Cursor await time** — the bound on each server wait for changes.
- **Mongo buffer capacity** — changes queued between stream reading and consumption; zero hands each change over directly.

### Isolation

- **Fixed JPA unit** — the single-store arrangement: one entity manager factory, optionally with its matching transaction manager; supported model types are discovered from its mappings. It serves only requests without a tenant.
- **Tenant JPA unit** — supply a resolver that declares the model types it serves and returns a unit certified for the exact requested tenant and namespace. Arc rejects a mismatched certificate.
- **Mongo operations resolver** — selects the operations used by observations, change streams and current state. The fixed one refuses any tenant.
- **Tenant-aware Mongo resolver** — returns operations certified for the exact requested tenant. Throw for an unknown tenant; never fall back to a default database.
- **Required tenancy** — set `cratis.arc.tenancy.required` to fail startup unless every mapped read model is served by exactly one tenant-certified resolver.
- **Tenant-bound Mongo access** — obtain mapped operations for an explicit tenant, or for the ambient tenant, resolved on every call. Arc does not establish the ambient scope for handlers; open it explicitly or pass the tenant. With no tenant it fails.
- **Fallback tenant** — construct the access with a fallback tenant only when non-tenanted code paths must deliberately use one.
- **Native collection access** — obtain a typed driver collection for an explicit or ambient tenant. Its name comes from the naming policy, not from Spring Data's document mapping.
- **Naming policy** — derives read-model collection names (pluralized) and property names for native access; turn pluralization off only to match an existing naming contract.

### Mapping and transactions

- **Concept storage in JPA** — a concrete attribute converter per concept for ordinary attributes; a one-column embedded identifier for concept identifiers.
- **Concept storage in MongoDB** — a concrete reading and writing scalar converter pair per concept, all registered in one custom-conversions configuration. A JSON converter is not a persistence mapping.
- **JPA command transactions** — `cratis.arc.spring-data.jpa.command-transactions-enabled`; only for a fixed store whose transaction manager uses the same entity manager factory.
- **Mongo command transactions** — `cratis.arc.spring-data.mongodb.command-transactions-enabled`; only for a fixed store whose single transaction manager shares the template's database factory.

Both transaction switches are off by default and tenant-routed stores are never enrolled. When enabled, the handler's persistence work must stay on the opening thread without suspending. A successful final command result commits; a failure rolls back.

## Boundaries to design for

- **No cross-store atomicity.** There is no distributed transaction across JPA, MongoDB and Chronicle. Chronicle completes after the local stores, so a local failure prevents the append, but one local store may already have committed when another store or Chronicle fails. Define reconciliation for partial or indeterminate outcomes.
- **Changing how a named value is stored.** A converter change does not rewrite stored data. Inspect representative existing rows or documents, keep the same physical scalar where possible, and test reading existing data, not only a fresh write. A real representation change needs an explicit data migration verified on existing data.
- **Renaming a collection.** Native access names the collection by the naming policy, while mapped access follows the document mapping; the two can differ for the same type. When a Chronicle projection writes the collection, the reader must name the same one. Renaming a live collection does not move data: rebuild or replay into the new name and compare a known tenant's reads before switching the reader or retiring the old collection.

## Pitfalls

- Returning a plain list from a query that binds `Pageable`: the total is lost. Return the Spring Data `Page`; Arc has no page type of its own to construct here.
- Treating repository injection, a notification's tenant label or a default database as tenant isolation.
- Expecting JPA observations to notice writes made by another process, a migration or a database console.
- Expecting observe single or observe by ID to signal deletion; they simply emit nothing new.
- Running Mongo observations against a standalone server or an emulator; change streams need a replica set.
- Suspending or switching thread inside a handler that relies on an enabled command transaction.
- Persisting a concept wrapper as an arbitrary object, or assuming one generic converter covers every concept.

## Verify

- Test against the real store: converters and identifier representation round-trip, a paged query reports the pre-page total, and the not-found case behaves as designed.
- With tenants, test two tenants end to end and prove an unknown tenant fails rather than reaching the default store.
- Prove Mongo snapshots against a real replica set; an emulator cannot prove change streams. Check that cancelling a subscription releases its cursor.
- For JPA observations, test that a committed write produces a new snapshot and a rolled-back write does not.
- Before enabling command transactions, test commit, rollback and that the handler never leaves the opening thread.

## Related skills

- `cratis-arc-expose-query` — declaring, authorizing and transporting the query.
- `cratis-arc-identity-and-tenancy-kotlin` — resolving and authorizing the tenant before any store is selected.
- `cratis-arc-isolate-tenant` — the tenant isolation decision across the application.
- `cratis-arc-testing-kotlin` — pipeline specs for commands and queries.
- `cratis-chronicle-select-client` — choosing how the application talks to Chronicle when state is event-derived.
