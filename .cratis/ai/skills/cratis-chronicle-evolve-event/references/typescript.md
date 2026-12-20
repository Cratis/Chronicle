<!-- cratis-ai-managed: skills/cratis-chronicle-evolve-event/references/typescript.md -->
# Evolve a stored event in a Node server

## Declare the shapes and the adjacent recipe

Use decorator-enabled TypeScript with `@cratis/chronicle` and `@cratis/fundamentals`. Names are illustrative. Here every historical dispatch used rail, and a location was exactly two codes separated by `/`. Verify those assumptions before using a constant or splitting a field.

```typescript
import { field } from '@cratis/fundamentals';
import { ChronicleClient, ChronicleOptions, EventGenerationDelivery, eventType, eventTypeMigration,
    type IEventMigrationBuilder, type IEventTypeMigration } from '@cratis/chronicle';

const id = 'parcel-dispatched'; // The deployed ID, not a new class name.
@eventType(id)
class ParcelDispatchedV1 {
    @field(String) lane = '';
    @field(String) location = '';
    @field(String) priority = '';
}

@eventType(id, 2)
class ParcelDispatched {
    @field(String) route = '';
    @field(String) depot = '';
    @field(String) bay = '';
    @field(String) mode = '';
    @field(String) priority = '';
}

@eventTypeMigration(ParcelDispatched, ParcelDispatchedV1)
class DispatchMigration implements IEventTypeMigration<ParcelDispatched, ParcelDispatchedV1> {
    upcast(b: IEventMigrationBuilder<ParcelDispatched, ParcelDispatchedV1>): void {
        b.properties(p => p.renamedFrom('route', 'lane')
            .split('depot', 'location', '/', 0).split('bay', 'location', '/', 1)
            .defaultValue('mode', 'rail')
            .mapValues('priority', 'priority', [{ from: 'rush', to: 'urgent' }]));
    }
    downcast(b: IEventMigrationBuilder<ParcelDispatchedV1, ParcelDispatched>): void {
        b.properties(p => p.renamedFrom('lane', 'route').combine('location', '/', 'depot', 'bay')
            .mapValues('priority', 'priority', [{ from: 'urgent', to: 'rush' }]));
    }
}
```

Generation defaults to 1; without an explicit ID the class name becomes the ID. The decorator checks the endpoints are decorated, share an ID and differ by exactly one generation. Retain earlier pairs as the chain grows. Use a migration class constructible with no arguments: the SDK instantiates it at registration to collect both declarations, not at replay to execute application logic.

- Unchanged fields pass through. If an entire direction needs no transformation, implement its required method with `{}`. Don't use `defaultValue` to simulate a schema default: it supplies a target value in that migration.
- Paths are target first, then source. Use serialized names, e.g. `p.renamedFrom('address.zone', 'address.area')` for shapes with those nested fields. Paths can traverse optional/nullable objects up to eight segments total, not array indices, dates or functions. Whole properties can be selected.
- `mapValues` takes ordered JSON payload pairs (including numbers, objects and explicit `null`), not TypeScript enum labels unless those labels are stored. First match wins; unmapped values pass through and an absent source produces no value. Match object key order to the payload. Test unmapped values against the target schema and avoid reversing a many-to-one table as if it were lossless.
- Generated schemas mark all generated properties required; a `?` on a TypeScript declaration alone does not authorize a compatible addition. Inspect the submitted schema. On a protected rename, annotate the relevant property on **both** shapes (e.g. `@pii()` from `@cratis/chronicle` on each personal-data field); the mapping is not a protection declaration.

## Register both generations

Supply both constructors explicitly: default event-type discovery keys by ID, so importing two classes with the same ID is not enough to retain both schemas. In a dedicated registration client with no other artifacts:

```typescript
const client = new ChronicleClient(ChronicleOptions.fromConnectionString(connectionString, {
    discoveryPatterns: [],
    clientArtifactsProvider: {
        eventTypes: [ParcelDispatchedV1, ParcelDispatched], eventTypeMigrations: [DispatchMigration],
        readModels: [], reactors: [], reducers: [], seeders: [], constraints: [], projections: [],
        webhooks: [], globalForHandlers: []
    }
}));
const store = await client.getEventStore(eventStoreName);
```

Use the configured connection string and existing store name. In an application provider retain its other artifacts.

## Verify delivery

Before switching readers, poll `store.eventLog.getForEventSourceIdAndEventTypes(sourceId, [ParcelDispatched])` for a known V1 fixture and assert the expected route, depot, bay, mode and priority. Append a V2 fixture and verify a V1 reader gets the expected lane, location and priority. Include missing/extra separators in the contract tests; stop if the conversion loses required meaning.

Compatibility delivery is the default. For a reader that needs the declared generation, register its handler with a pin:

```typescript
await store.reactors.register('dispatch-labels', b => b
    .on(ParcelDispatchedV1, (event, context) => {
        console.log(event.lane, context.eventType.generation.value, context.appendedGeneration?.value);
    })
    .withEventGenerationDelivery(EventGenerationDelivery.Pinned));
```

For a class reactor use `@reactor('dispatch-labels', undefined, EventGenerationDelivery.Pinned)` instead. For a class reducer use `@reducer('dispatch-counts', undefined, DispatchCounts, true, EventGenerationDelivery.Pinned)` with the application's read model. Subscribe to one generation per ID. Verify delivered generation separately from original appended generation (possibly absent), during live processing and catch-up. Pinned delivery alone does not prove a representation has been stored.

## Not supported in this SDK

- A bidirectional value-table declaration: call `mapValues` independently in each direction, as above.
- An additional client generation-validation switch: the client always asks the kernel to validate the generation chain, so an incomplete chain fails registration. Keep every adjacent pair and both schemas, check kernel registration and replay representative payloads in both directions.
