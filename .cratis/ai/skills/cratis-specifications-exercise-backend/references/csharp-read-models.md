<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp-read-models.md -->
# Prove a C# projected or reduced row with ReadModelScenario

## Contents

- Run the application's definition
- Members
- Failures that name the cause
- Share or isolate the in-memory store
- ProjectionSlice

Names are illustrative; the application's own domain language replaces them.

## Run the application's definition

`ReadModelScenario<TReadModel>` (namespace `Cratis.Chronicle.Testing.ReadModels`) runs the application's discovered projection or reducer for that model.

- **Route events as production does.** `Given.ForEventSource(id).Events(...)` uses the source alone; add `.OnStream(...)` or `.WithTags(...)` when the model depends on them. A one-source happy path can conceal a broken join or key.
- **Read the result by key.** `scenario.Instance` is the single materialized instance and throws when there are several; use `scenario.InstanceForEventSourceId(id)` or `scenario.Instances` then. `ShouldPartiallyMatchReadModel(id, new { Status = "Held" })` recursively checks only the listed public properties at that key, `ShouldExactlyMatchReadModel(id, expected)` the complete public property set, and `ShouldHaveNoReadModel(id)` absence. For all three:
  - The `id` is the materialized read-model key, which is not the appending event's source when the definition keys the model by something else. Assert at the key the definition produces.
  - Scalar and concept types compare strictly and property names are case-sensitive: an expected `12` (`int`) does not match a `decimal` `12m`, and a primitive does not match its concept. Write the expected value in the property's declared type; a type difference is a real failure, not noise to work around. A listed `null` is an expected value: to ignore a property in a partial match, leave it out.
  - Collections must have equal length and order; dictionary entries match by key. A failure throws `ReadModelAssertionFailed` naming the model, the key and the first differing member.
  - The exact form adds completeness only. It does not repair a wrong key or a wrong type.
- **Several sources feed one model.** `CollectEventsFor(id, events)` accumulates events per source and they are processed together on the next read, which a model with children from other streams needs; `await ProcessEventsFor(id, events)` collects bare events for the next read.
- **Start from existing state when that is the premise.** `await scenario.Given.ForEventSource(id).ReadModel(existing)` seeds an instance; later events fold on top of it. `Given.ForKey(...)` seeds a composite key. Seeding the same key twice throws `ReadModelAlreadySeeded`.
- **Reuse real envelopes.** `ProcessAppendedEvents(events)` applies `AppendedEvent` values captured elsewhere with their original context. Only an envelope carries the original `Occurred`, including its UTC offset: a bare event passed to `Given...Events(...)` or `ProcessEventsFor` gets the time of the spec run. A regression about a value taken from the event context therefore needs the envelopes. `DateTimeOffset` equality compares the instant and ignores the offset, so `ShouldEqual` passes when only the offset changed: assert `actual.EqualsExact(expected)` or the `Offset` as well.
- **Do not replace the definition under test.** `WithProjection(builder => ...)` overrides discovery, including a discovered reducer, so the spec then proves the inline recipe instead of the application's. Use it only for a model with no definition of its own. A missing or ambiguous definition is a failure to fix, not a reason to substitute one.
- **Catch a silent drop.** `WithStrictEventSubscription()` makes a seeded event the model does not subscribe to throw instead of being ignored.

For a join, seed events in production order and assert the result at the referencing entity’s materialized key. If either source can arrive first, cover both orders.

When the projection maps occurrence time, bare events have synthetic times. Give the event a fixed context instead (`Cratis.Chronicle.Events`), e.g. `var context = EventContext.EmptyWithEventSourceId(id) with { EventType = Cratis.Chronicle.Testing.Defaults.Instance.EventTypes.GetEventTypeFor(payload.GetType()), SequenceNumber = 0UL, Occurred = System.DateTimeOffset.UnixEpoch };` then `await scenario.ProcessAppendedEvents([new AppendedEvent(context, payload)]);`. This example starts with an empty history. Keep sequence numbers unique across all inputs: bare events take their zero-based input index, so an envelope at `0UL` conflicts with a bare event in the first position.

Cover these cases once each where they are meaningful, asserting concrete values and absence:

| Case | Assert |
| --- | --- |
| No events | No instance exists |
| Create | The instance has the key and every mapped value |
| Update | Every field mapped by that event changed as intended, and unrelated values kept theirs |
| Sibling | A second source's instance is untouched |
| Remove | Each removal path deletes the addressed instance or child and leaves other keys untouched |
| Clear | Each clearing path takes a previously populated value to its intended cleared value without deleting the instance or clearing unrelated fields |
| Recreate | A later create after removal yields a fresh instance |
| Child join | Update and remove the addressed child by its key; assert the matching siblings keep their keys and values. |

Compare every mapped field against a distinguishing input; default values alone can hide a broken mapping. Use an exact match when the full instance is the contract, or assert the mapped fields explicitly. Exercise each distinct removal or clearing event from populated state so a missing mapping cannot pass. Share an event sequence per read model; add a class when a removal, clearing path or different key needs its own sequence, not for every field.

## Members

| Member | Use |
| --- | --- |
| `new ReadModelScenario<T>()` | Run the discovered projection or reducer for `T` |
| `new ReadModelScenario<T>(initialState)` | Fold events on top of an initial instance; overloads add an `IServiceProvider` or a `Defaults` |
| `Services` | Register what a reducer's dependencies need, before the first event |
| `Given.ForEventSource(id)` | Start seeding for a source; then `.OnStream(eventSourceType, eventStreamType, eventStreamId)`, `.WithTags(...)`, `.Events(...)` or `.ReadModel(existing)` |
| `Given.ForKey(keyParts).ReadModel(existing)` | Seed an instance under a composite key given as named parts |
| `Instance` | The single instance; `null` when none, throws when several |
| `Instances` | All instances by event source id |
| `InstanceForEventSourceId(id)` / `InstanceForKey(keyParts)` | One instance, or `null` |
| `ReadModels` | The seeded and materialized models through the client's read-model API |
| `ShouldPartiallyMatchReadModel(id, expected)` / `ShouldExactlyMatchReadModel(id, expected)` / `ShouldHaveNoReadModel(id)` | Listed properties match / every public property matches / nothing exists at that key |
| `CollectEventsFor(id, events)` / `await ProcessEventsFor(id, events)` | Accumulate events for a source; both are folded on the next read |
| `CollectReadModelFor(id, instance)` | Seed the fold for that key and expose it through `ReadModels`; a model with no projection or reducer is only registered for keyed lookups |
| `ProcessAppendedEvents(events)` | Apply captured `AppendedEvent` envelopes with their context |
| `ClientArtifactsProvider` | The artifacts the scenario discovered |
| `WithStrictEventSubscription()` | A seeded event the model does not handle throws |
| `WithStrictFidelity()` | A model that depends on a behavior the in-process harness substitutes fails instead of passing on an approximation |
| `Substitutions` | The substituted layers this model's shape reaches, each with `Layer`, `Shape` and `Consequence`; readable before seeding |
| `WithProjection(builder => ...)` | Inline definition for a model with none of its own |
| `Dispose()` | Release the scenario |

An update-only event for an instance that does not exist is discarded, as at runtime; seed the creating event first.

A green scenario proves the mapping in process. When `Substitutions` is not empty, the listed behavior is only proven against a running store (see Running kernel and HTTP host).

| `Layer` | Reported when the model | What the harness does instead |
| --- | --- | --- |
| `Sink` | Has an identifier property (`[Key]`, `[Subject]` or `Id`) whose underlying type is not `Guid`, or a root-level removal (`RemovedWith`/`RemovedWithJoin`) | Models the stored key and the delete in memory; the real sink's storage and delete are not exercised |
| `JoinKeyResolution` | Has a join on the root or on any child collection or nested object | Corrects the join key against its own in-memory sink instead of resolving it as a deployed store does |
| `DeferredKeyHandling` | Has a child collection or nested object whose parent key is anything other than the event source id | Retries keys after the seeded events instead of deferring and redelivering when the parent arrives |
| `Compliance` | Carries compliance or security metadata in its schema (such as `[PII]` or `[Encrypted]`) | Projects and reads plaintext; encryption, the subject or scope it is keyed by and what an erased subject reads back are not exercised |

An empty list still does not cover storage or observer delivery. Because the check reads the model's shape, `WithStrictFidelity()` makes reading a result throw `ReadModelDependsOnSubstitutedLayer` even when nothing was seeded.

## Failures that name the cause

Seeding never folds: `Given...Events(...)`, `ProcessEventsFor` and `ProcessAppendedEvents` only collect events. The projection or reducer runs on the first read: `Instance`, `Instances`, `InstanceForEventSourceId` or a `Should...ReadModel` assertion. `InstanceForKey` reads only keys seeded by name: before any named seed it returns `null`; after one, key parts that do not match the named key throw `InvalidReadModelSeedKey`, and a valid key that was not seeded returns `null`. Getting `ReadModels` does not fold. Its single-key `GetInstanceById(key)` folds the scenario's input first only when model instances were seeded; the stream overload `GetInstanceById(eventSourceId, eventStreamId)` skips that step and folds the stream's events from the log on each read. Fold failures such as `ReducerFailed` and `ReducerDeferred` are thrown from that read, so wrap the read, not the seed, in `Catch.Exception` in `Because`.

| Thrown | Means | Do |
| --- | --- | --- |
| `NoReadModelHandlerFound` | No reducer, projection or model-bound mapping was discovered for the model | Fix the definition or its discovery; do not paper over it with `WithProjection` |
| `MultipleInstancesMaterialized` | `Instance` was read while several keyed instances exist | Read the intended one with `InstanceForEventSourceId(id)` or `InstanceForKey(...)` |
| `ReadModelAlreadySeeded` | The same key was seeded twice | Seed each key once |
| `ConflictingReadModelSeeds` | One identity was seeded both by event source and by named key parts | Seed each identity once, one way |
| `InvalidReadModelSeedKey` | `Given.ForKey(keyParts)` does not match the projection's composite key: wrong part names, no composite-key projection (a reducer has none), or no identifier property | Pass exactly the key parts the projection maps |
| `ReadModelSeedProjectionCannotChange` | `WithProjection(...)` after a named key was seeded | Call `WithProjection` first, or use another scenario |
| `ReducerFailed` | The reducer threw or returned an error while folding; the message carries its errors and stack trace | Fix the reducer. A running store would pause that partition |
| `ReducerDeferred` | A batch reducer deferred the event source, so no read model was written; `RetryAfter` holds the requested delay | Assert the deferral with `Catch.Exception`, or arrange the state that lets it proceed |
| `ReadModelDependsOnSubstitutedLayer` | Under `WithStrictFidelity()`, the model depends on behaviour the harness substitutes | Prove that model against a running store |
| `ProjectionDefinitionBuildFailed` | The projection's definition is invalid; the inner exception names the cause | Fix the projection |
| `UnsubscribedEventSeeded` | Under `WithStrictEventSubscription()`, a seeded event is not one the projection subscribes to | Remove the event or add the missing mapping |

## Share or isolate the in-memory store

`EventStoreForTesting` (namespace `Cratis.Chronicle.Testing.Events`) is the in-memory `IEventStore` behind Chronicle scenarios. A scenario constructed directly creates a private one when it first needs it; a scenario created from a store borrows that store; a `ReactorScenario` constructed with an `eventStore` argument uses the store it was given. A spec for one read model never needs to construct a store.

- **Fold several read models against one store.** Test infrastructure that already holds an `EventStoreForTesting` calls `store.CreateReadModelScenario<TReadModel>()` instead of constructing a scenario per model. The scenario borrows the store's discovered artifacts, event types and serialization, and owns its own input, seeds and instances. It folds only the events it is given, never the store's event log: pass the events selected from the log to `ProcessAppendedEvents`. Disposing it leaves the store usable.
- **Isolate schema generation.** Stores built without a custom service provider share a JSON schema generator with other stores of equivalent setup: the same naming policy and the same compliance and security metadata provider types. Stores whose setup differs get different generators, so sharing is per setup, not one generator for the whole process. Each store still gets its own copies of the generated schemas. Set the static `EventStoreForTesting.ShareSchemaGenerator = false` once in suite setup when specs need a fresh generator per store, for example when the same metadata providers must answer differently between stores. It affects only stores constructed afterwards, so never toggle it between specs that run concurrently. A store given a custom service provider always gets a fresh generator. `EventStoreForTesting.ShareApplicationMetadata` (default `true`) likewise lets stores over equivalent artifacts reuse discovered event types and model-bound projection definitions; each store still gets its own copies. Set it to `false` under the same rule, only when discovery must rerun per store. Setting `ShareSchemaGenerator = false`, a custom service provider or explicit artifacts already turns it off.

## ProjectionSlice

`ProjectionSlice<TReadModel>` (namespace `Cratis.Chronicle.Testing.Slices`) is the given/run/then shape over the same engine: `new ProjectionSlice<T>()` (or with `Defaults`), `.GivenEvents(id, events)` per source, `await Run()`, then chain `Then.ShouldPartiallyMatchReadModel(id, expected)`, `.ShouldExactlyMatchReadModel(id, expected)`, `.ShouldHaveNoReadModel(id)` or `.Should(scenario => ...)`. `Scenario` exposes the underlying `ReadModelScenario<T>` for routing, seeded state or strictness. Choose it when the spec reads as "given these events, then this row"; use the scenario directly for streams, tags or seeded state. Await `Run()`, not the assertions: they synchronously return a chainable outcome. Keep direct reducer transition specs separate from this wiring check. Disposing the slice disposes its scenario. After that, `GivenEvents`, `Run` and `Then` throw `SliceDisposed`; another `Dispose` does nothing, and `Scenario` still returns the disposed scenario, so do not use it.
