---
name: cratis-arc-spring-data-kotlin
description: Use when wiring Spring Data JPA or MongoDB persistence, current-state injection or storage-backed observations in an Arc Kotlin application (Kotlin only). Not for building a Chronicle projection (use cratis-chronicle-project-view).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-arc-spring-data-kotlin/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Use Spring Data with Arc in Kotlin

Keep Spring Data responsible for persistence and Arc responsible for the
model-bound command/query pipeline. Repository injection alone does not isolate
tenants or turn a repository into an observable source.

## Install

Start with the application’s existing store. Add `io.cratis:arc-spring-data-jpa`
for a relational store or `io.cratis:arc-spring-data-mongodb` for documents.
Both include the Arc Spring Boot
starter and corresponding Spring Data starter. Spring owns repository discovery,
datasource/entity manager, Mongo client and their standard configuration.

## Query a mapped read model

JPA example (requires the application's normal JPA entity/no-arg setup):

```kotlin
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import io.cratis.arc.artifacts.FromServices
import io.cratis.arc.artifacts.ReadModel
import jakarta.persistence.Entity
import jakarta.persistence.Id
import org.springframework.data.jpa.repository.JpaRepository

@Entity
@ReadModel
data class TaskView(@Id val id: String = "", val title: String = "") {
    companion object {
        @JvmStatic
        fun all(@FromServices tasks: TaskViewRepository): List<TaskView> = tasks.findAll()
    }
}

interface TaskViewRepository : JpaRepository<TaskView, String>
```

Choose `MongoRepository` when the model is a MongoDB document. The same
`@FromServices` pattern works with repository fragments or application query services.
Protect the query with the application's authorization policy; mapping does
not make it safe to expose anonymously.

A query can declare exact non-null Spring Data Commons `Pageable` and `Sort`.
KSP binds them from the captured `QueryRequest`, not thread-local request scope.
Such queries must return exact `org.springframework.data.domain.Page<T>`;
Arc normalizes it into `QueryPage<T>` before rendering, preserving pre-page
total count. Page size zero means unpaged; blank sort field means unsorted.
Do not confuse Spring Data `Page<T>` with a nonexistent Arc `Page<T>`.

## Current state in a command

Mapped `@ReadModel` types are owned by contextual
`CanResolveReadModelForCommand` providers. JPA claims `DECLARED` ownership;
MongoDB claims `FALLBACK`, so an explicit JPA/Chronicle/application owner wins.
Equal-strength claims fail startup. Registry-owned model parameters resolve
before ordinary services, using the generated command key and captured tenant.
Keys must already match the persistence identifier type, not need coercion.
Missing required rows or keys yield `dependencyUnavailable`; nullable Kotlin
parameters observe absence. Resolver failures remain exceptions.

## Stream storage snapshots

Mongo example excerpt inside a `TaskView` companion object (the type has an
`active` property and is Mongo-mapped):

```kotlin
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import io.cratis.arc.springdata.mongodb.MongoObservableQuery
import io.cratis.arc.springdata.mongodb.observe
import kotlinx.coroutines.flow.Flow
import org.springframework.data.mongodb.core.query.Criteria

@JvmStatic
fun active(@FromServices queries: MongoObservableQuery): Flow<List<TaskView>> =
    queries.observe<TaskView>(Criteria.where("active").`is`(true))
```

`observe`, `observeList`, `observeSingle`, `observeById`, `observeShared` are
extensions on Arc's `MongoObservableQuery` or `JpaObservableQuery`, not foreign
repositories or collections. Import the extensions from the store's package.
Flows are cold and close their subscription on cancellation. `observeShared`
explicitly shares one subscription and replays the latest complete snapshot.

MongoDB change streams require a replica set or sharded cluster; invalidations
cause a fresh filtered snapshot so rows that stop matching disappear. JPA
observations are **in-process only**: publish committed changes through
`DatabaseChangePublisher`. There is no silent polling or cross-process JPA
notification. In Java, subscribe to the `Flow.Publisher` from
`MongoObservations.observe(queries, TaskView.class, criteria)` for the same MongoDB snapshot pattern.
A tenant label on a JPA notification is not storage isolation.

Read [storage boundaries](references/storage-boundaries.md) when selecting a tenant’s store, persisting concepts, or enabling command transactions.

## Verify

- Run `./gradlew build`, pipeline specs via `cratis-arc-testing-kotlin`, and
  real-store tests for converters, paging counts and tenant isolation.
- Verify missing/unknown tenants cannot access the default store.
- Exercise Mongo snapshots against a real replica set; an in-memory emulator
  cannot prove change streams. Verify cancellation releases the cursor.
- For JPA, verify committed notifications, rollback suppression and the intended
  in-process boundary; test thread affinity before enabling transactions.

For query transport, use `cratis-arc-expose-query`. For the Chronicle JVM client, use the `cratis-chronicle-select-client` skill (in `cratis/chronicle`); this skill covers Spring Data observation.

For an existing projection, read [how to change collection names safely](references/read-model-naming.md).
