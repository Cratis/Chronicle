---
title: Evolving event schemas with Cratis Chronicle generations
description: Cratis Chronicle generations let old and new event schemas coexist. Define translations between versions and understand background backfill limits.
---

Cratis Chronicle event generations let readers use different versions of an event schema without replacing the stored representation. When `Name` becomes `FirstName` and `LastName`, you define how the kernel translates between the two shapes. New code can read the new generation while older code continues to read the one it understands.

Use generations for a schema change to the same business fact. The migration defines the translation; it cannot infer information the original event did not record. For example, splitting a person's name requires a deliberate rule for names that do not fit a first-name/last-name pattern.

## Add a property in place

By default, client-owned event types accept [additive schema evolution](hosting/configuration/root-properties.md#additive-event-type-schema-evolution) in every event store. A server administrator can opt individual stores out using `strictEventTypeSchemaEventStores`, which requires a new generation for additions in those stores. This policy is server-side and never permits in-place evolution of kernel-owned system event types. The former `additiveEventTypeSchemaEvolutionEventStores` opt-in list is deprecated and ignored.

In stores that are not opted out, a client can add a property with a default to an existing generation, including inside existing objects, array items, and referenced `$defs`. The kernel stores new properties as optional, even if the incoming schema marks them required, so older clients can still append without them. Append validation does not fill in defaults. The kernel marks the additions with `x-addedInPlace`, a schema annotation, so a newer client can re-register the same properties as required without changing their stored optionality or evolving the schema again. Removing, renaming, or retyping a property still requires a new generation. Previously tolerated changes, including annotations, nullability markers, enum additions and protection metadata additions, remain tolerated.

The kernel conditionally replaces the registered schema, invalidates schema caches across the cluster, and records an `EventTypeSchemaEvolved` system event and log entry. It does not rewrite historical payloads, create a generation, or start a backfill.

When a stored event is read, the kernel fills missing properties from the recorded defaults, including inside nested objects and array items. Projections, reducers, observers, and clients all see the same value. An explicit value, including `null`, is not replaced. A recorded default is frozen: changing it is breaking and requires a new generation. Re-registering the same default does not evolve the schema again.

For .NET events, use a deterministic property initializer or a constructor parameter default. For a value type without either, the client proposes the type default, such as zero or `false`. The kernel rejects a new non-nullable reference property without a default, a protected addition with a default, and a required boolean schema declaration in `$defs` without a default. A protected addition includes one marked `[PII]`, `[Encrypted]`, or with other protection metadata. Use a new generation when the addition cannot meet these rules. Defaults are not inferred historical facts; avoid using added properties to key, join, or identify historical events.

Adding `[PII]` or `[Encrypted]` to an existing property does not retroactively protect events already stored. Plan a separate treatment of historical data; re-registration is not encryption or redaction.

The read-only registration check reports `Identical`, `Tolerated`, `Additive`, `Subset`, or `Breaking` independently of whether the policy accepts the change. `Subset` reports omitted stored properties, not removal from storage. An accepted registration that adds protection to an existing property keeps its schema classification and carries `keyword: protection`, the affected `path`, and a warning in `reason`. Breaking changes still require a new generation. Concurrent conflicting registrations are rejected rather than overwriting another client's change; identical concurrent additions converge without a second schema write.

## Translate, never edit

Each schema version of an event type is a generation. You define translations between adjacent generations in both directions: an upcast turns an older shape into a newer one, and a downcast turns the newer shape back into the older one. These mappings determine what each reader receives; do not assume that an automatically reversible transformation exists for every change.

```mermaid
flowchart LR
    E["UserRegistered (gen 1, as written)"] -->|upcast| E2["gen 2 — FirstName · LastName"]
    E2 -->|downcast| E
    E -->|stored| S[(Both kept)]
    E2 -->|stored| S
```

With a registered 1→2 migration, appending a generation-1 event stores both generation 1 and the upcasted generation 2. Appending generation 2 also produces generation 1 through the downcast. The kernel stores the configured generations, so a consumer does not need to perform the translation on each read.

That lets two application versions use the same stored event: a newer service reads generation 2 while an older service reads generation 1. Their deployments need not happen together for this schema change, provided the mappings supply the data each version expects. Kernel upgrades have a separate rollout requirement, described below.

For events already stored, registering a new generation starts a background backfill job for that event type in the default namespace's event log only. It does not backfill other namespaces or event sequences. The job adds missing representations and leaves existing ones unchanged. Changing a migration definition alone neither replaces those representations nor starts another backfill.

The backfill uses revised content when a separate revision is present. Otherwise, it uses the known appended generation's base content. If the appended generation is unknown or its content is missing, it falls back to the highest stored base generation; an unknown appended generation remains unknown. Each addition records its source and migration-definition version alongside its content and hash. A concurrent revision, redaction, or competing backfill can prevent the write: the job re-reads and retries once, then logs and skips the event if the conflict persists.

Add-only backfill preserves what is currently stored, not content already lost. Earlier backfills may have overwritten generations, and SQL revisions replace generation content in place; upgrading cannot recover those originals.

Register new generations only after every kernel silo has been upgraded. A silo is an Orleans server instance. During a rolling upgrade, workers on the older release can still run replace-all backfills and overwrite content.

## Why the kernel owns this

The kernel applies registered migration definitions during append, independently of the client that sent the event. Application code declares the mapping, but the server performs the translation and stores the resulting generations. An older client does not need new migration code merely to keep reading its registered generation.

Server-side enforcement also matters when different writers must obey the same uniqueness rule. [Understanding constraints](./understanding-constraints) explains that related decision: which rules belong in the append path rather than in an application's read-before-write check.

## Where to go next

Use [Migrations](/chronicle/migrations/) to check declaration, registration, and validation details for your client. Then follow [Evolve an event](/chronicle/scenarios/evolve-an-event/) to define a generation change. Before deploying it, decide how both mappings handle missing information and confirm that the backfill scope covers the history your readers need.
