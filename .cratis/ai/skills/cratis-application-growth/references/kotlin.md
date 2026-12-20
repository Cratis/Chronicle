<!-- cratis-ai-managed: skills/cratis-application-growth/references/kotlin.md -->
# Growing a Cratis application in Kotlin

Use the JVM Chronicle client for stored declarations and Arc for hosted routes. Keep package moves separate from logical identity changes.

## Identity pinning

For example, annotate the model with `@ReadModel(id = "parcel-summary")` before renaming it, if that is the ID already registered. Verify `parcel-summary` is still registered, its owning observer did not restart, and the old projected data can still be read.

- `@EventType(id, generation, tombstone)` pins a contract; use the tombstone flag only for an event intended as a deletion marker.
- `@Reactor(id, eventSequence)` pins progress identity and can select the input. Preserve store, namespace and sequence for continuity.
- `@Reducer(id, eventSequence, isActive, maxConcurrency)` pins the reducer. Use passive rather than active maintenance only when the model should be computed on demand; set concurrency to one if a reducer must serialize work across event sources in a delivered page.
- `@Projection(id, eventSequence)` pins the projection independently of its model. `@ReadModel(id, displayName)` pins the model identifier; display name is only a label.
- Use `store.eventStoreSubscriptions.subscribe(id, sourceEventStore) { ... }` for cross-store delivery; bind the observer to the producer's inbox, not a local log. Do not apply the C# assembly-origin inference.

## Naming policy

The default container is the read-model identifier. To match an existing sink/reader, use `ChronicleOptions.withReadModelNamingPolicy { type -> ... }` to choose a container using the class. This sets a storage name, not the registered model ID. Avoid inadvertently changing every model's container when adapting an existing policy.

## Identity drift and orphan observers

Not supported in this SDK: the C#/Elixir drift policy — compare stored IDs and sequence positions with your declarations and gate on mismatches. `IObservers.getAll()` lists the current namespace. `IObservers.remove(observerId)` takes an ID only; use the operational path with a sequence when needed. Neither an empty diff nor removal proves a moved model is current; exercise the actual view.

## Slice location and routes

Read `ApiEndpointOptions` (`routePrefix`, `segmentsToSkipForRoute`, `includeCommandNameInRoute`, `includeQueryNameInRoute`) separately from artifact organization. For example, use Arc's `@Path("/api/shipments/status")` on a query method to preserve that URL during a package move. Explicit descriptors use `RouteOptions.path`. Compare resolved paths, generated client references and observable query identities with the deployed host. Check neighbors before changing name-suffix options.

## Discovery and dependency injection

`ChronicleOptions.withArtifactsFrom("com.example.shipments")` narrows discovery to a package and descendants. Include the new prefix if the extraction crosses that boundary, make sure the module is on the host classpath, and confirm each artifact reaches registration. Alternatively supply explicit artifacts through the Chronicle artifact provider.

Not supported in this SDK: C# assembly-level slice markers, MSBuild proxy controls or endpoint groups — set explicit metadata, use the JVM host's proxy tooling, compose dependencies in the host, and use the host/framework to enforce a private access boundary.
