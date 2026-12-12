# Production-shaped benchmark workloads

This library generates synthetic definitions and events without starting Chronicle or a database.
The same catalog is shared by every namespace. Event streams are lazy: consuming one namespace
keeps track of entities seen there but does not retain previous event payloads.

## Profiles

| Setting | `full` | `tenth` |
| --- | ---: | ---: |
| Namespaces | 14 | 14 |
| Event types | 1,800 | 180 |
| Event source types | 150 | 15 |
| Constraints | 82 | 8 |
| Reactors | 267 | 27 |
| Reducers | 170 | 17 |
| Projections | 447 | 45 |
| Read models | 617 | 62 |
| Observers across namespaces | 12,376 | 1,246 |
| Events per namespace | 100,000 | 10,000 |
| Entity pool per source type | 2,000 | 200 |
| Named tag values | 5,000 | 500 |

The definition counts are per namespace. Both profiles concentrate events on a subset of types
and frequently reused source IDs, with explicit and default source and stream keys, tags,
named tags, subjects, monotonic occurrence times, and weighted ASCII JSON payload sizes.

## Reproducibility

Load a profile with `ShapeProfiles.Load` and pass it to `ShapeCatalog.Generate`. The profile's
`catalogSeed` drives the definitions, using separate random scopes for each kind. Pass an
event seed to `ShapeEvents` (default convention: `ShapeEvents.DefaultSeed`, or `1`) to draw an
event stream without changing the catalog. `ForNamespace` starts from that namespace's own seed
scope on every enumeration.

Identify a run with its profile name, profile hash, and event seed. The profile hash is lowercase
SHA-256 over the generator version, a newline, and the canonical compact camel-case profile JSON.
It does not depend on the resource's whitespace or on the event seed. `ShapeCatalog.Digest` hashes
ordered definitions, and `ShapeDigest.Of` hashes a stream in enumeration order. Seed derivation,
SplitMix64, and Zipf sampling use fixed byte order and integer arithmetic. Generation does not
consult a clock or use hash-set enumeration order or floating-point calculations.

## Contract messages and sessions

`ShapeContracts.Create(catalog, eventStore, sinkTypeId)` builds registration messages with the
caller's sink type (for example, `InMemory`). `SessionFor(namespace, connectionId, registrant)`
uses the caller's connection and registrant and groups requests into four ordered waves:

1. Ensure the event store and the namespace required by the harness.
2. Register event types and explicit event sources.
3. Register read models.
4. Register constraints, projections, reactors, and reducers.

Each wave must finish before the next starts; requests in the same wave may run concurrently.
Nothing is sent by this library. Sessions share definitions and store-level requests, which callers
must not mutate. `Measure()` counts messages and protobuf wire bytes and computes a SHA-256 digest
of the bytes framed by request type and length.
`ShapeSubscriber` acknowledges reactor and reducer deliveries immediately, after a caller-timed delay, or not at all until cancellation.

## Delivery slices

1. Profiles, catalog with event type registrations, lazy event data, and specs (this slice).
2. Remaining registration contracts, namespace sessions, and configurable subscribers.
3. Kernel observer footprint mode using the profiles.
4. Storage loaders and explain-plan inputs for MongoDB and SQL.
