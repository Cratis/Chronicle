<!-- cratis-ai-managed: skills/cratis-application-growth/references/typescript.md -->
# Growing a Cratis application in TypeScript

Use the Node Chronicle client and Arc host for server moves; regenerate frontend proxies from the actual server catalog. Browser-only packages do not register server artifacts.

## Identity pinning

Pin stored values before renaming. For example, use `@eventType('ParcelScanned')` on the original class and retain the decorator when renaming the class to `ShipmentScanned`. Verify only `ParcelScanned` remains registered and its historical events still deserialize.

- `@eventType(id, generation, tombstone)` identifies a generation; use the tombstone flag only for a deletion-marker event, not to retire a class name.
- `@reactor(id, eventSequenceId, generationDelivery)` pins the ID and optionally chooses the input sequence and generation delivery. Preserve sequence and use `ReactorDelivery.id` (fourth handler argument) for compatible effect receipts; the handler can run again.
- `@reducer(id, eventSequenceId, readModel, isActive, generationDelivery)` pins the ID independently of the model; choose a different input or activation only deliberately.
- `@projection(id, readModelType, eventSequenceId)` pins the projection ID independently of model/sequence. For a fluent definition use `store.projections.registerFor(Model, define, id)`; `registerModelBound(Model)` registers a model-bound projection.
- `@readModel(id)` or `static readonly readModelId` pins the Chronicle model identity. These are not the Arc route identity. Do not declare conflicting definitions with the same ID.
- For cross-store events use `store.subscriptions.subscribe` and observe the producer's inbox. Do not adapt C# assembly-origin inference.

## Naming policy

`ChronicleOptions.readModelNamingPolicy` is a function of the model identifier and optional model class. Without it, the container name equals the identifier. A pinned ID preserves that default destination; custom policies can still change it after a class rename. Check the effective definition and a stored row.

## Identity drift

Not supported in this SDK: the C#/Elixir registration drift policy — diff stored IDs, schemas and positions against the explicit or discovered catalog in your gates; verify registration and historical reads before allowing rollout.

## Orphan observers

`store.observers.getAll()` inventories the current namespace. After checking every namespace and client, use the operational removal path in this skill with the correct sequence; `store.observers.remove(observerId)` takes an ID only. Do not remove to force a replay.

## Slice location and routes

Give model-bound artifacts a stable `namespace` via `@command` or Arc's `@readModel` when filesystem/module organization changes. Use `@path('/api/shipments/scan')` on a command or query (class or query method as applicable), or `path` in the descriptor passed to `defineCommand`/`defineQuery`. Check `routePrefix`, `segmentsToSkipForRoute`, `includeCommandNameInRoute` and `includeQueryNameInRoute` in generated API options; colliding namespace peers restore omitted names. Regenerate proxies and test URLs, validation, and observable subscription IDs separately.

## Discovery

Import the modules supplying decorators; set `ChronicleOptions.discoveryPatterns` if the client should load additional files, and confirm globs still hit the compiled output after package extraction. Explicit registrations are useful when discovery is too broad or a package must be opt-in. For a reactor, `store.reactors.register(id, define)` registers a delegate instead of a discovered class.

## Dependency injection

Not supported in this SDK: .NET assembly convention binding, slice namespace attributes or port-scoped endpoint groups — compose services explicitly, set route/namespace metadata, and isolate private endpoints in a separate protected host or ingress configuration.
