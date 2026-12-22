<!-- cratis-ai-managed: skills/cratis-chronicle-evolve-event/references/kotlin.md -->
# Evolve an event in Kotlin

Keep the deployed ID on both `@EventType` classes. Omitting the ID uses the simple class name; renaming the class would then change identity. Generation defaults to 1. `tombstone` marks a tombstone event, not a retired generation; leave it unset for ordinary facts.

## Declare one adjacent edge

Names are illustrative. In this contract a bay has exactly two slash-free components, and all historical assignments were manual. If either assumption fails, this migration is not truthful.

```kotlin
import io.cratis.chronicle.events.EventType
import io.cratis.chronicle.events.migrations.EventTypeMigration
import io.cratis.chronicle.events.migrations.EventTypeMigrationBuilder

@EventType(id = "BayAssigned")
data class BayAssignedV1(val pallet: String, val bay: String, val lane: String)

@EventType(id = "BayAssigned", generation = 2)
data class BayAssignedV2(
    val pallet: String, val aisle: String, val slot: String,
    val route: String, val manual: Boolean
)

class BayMigration : EventTypeMigration<BayAssignedV2, BayAssignedV1>(
    BayAssignedV2::class, BayAssignedV1::class
) {
    override fun upcast(builder: EventTypeMigrationBuilder<BayAssignedV2, BayAssignedV1>) {
        builder.renamedFrom(BayAssignedV2::route, BayAssignedV1::lane)
            .split(BayAssignedV2::aisle, BayAssignedV1::bay, "/", 0)
            .split(BayAssignedV2::slot, BayAssignedV1::bay, "/", 1)
            .defaultValue(BayAssignedV2::manual, true)
    }

    override fun downcast(builder: EventTypeMigrationBuilder<BayAssignedV1, BayAssignedV2>) {
        builder.renamedFrom(BayAssignedV1::lane, BayAssignedV2::route)
            .combine(BayAssignedV1::bay, "/", BayAssignedV2::aisle, BayAssignedV2::slot)
    }
}
```

`pallet` passes through without a rule. Omit a direction's override entirely if it needs no rules: both callbacks default to no operations. All four operations also accept strings instead of property references; use serialized paths such as `builder.renamedFrom("destination.route", "destination.lane")` for nested fields. Property references supply simple Kotlin property names, not nested selectors or serialization aliases. Specify each target only once per direction; another rule for that target replaces the first. `toJson()` on the builder shows the declaration, not a migrated payload.

## Register both generations

Include the two event classes and the concrete migration in artifact discovery. Scope the scan with `options.withArtifactsFrom("shipping.events")` if needed (use the returned options). Use a Kotlin object or a migration class constructible without arguments. Alternatively, in explicit-registration mode, register together from a suspending context:

```kotlin
eventStore.eventTypes.register(BayAssignedV1::class, BayAssignedV2::class, BayMigration::class)
val generations = eventStore.eventTypes.getAllGenerationsForEventType("BayAssigned")
```

## Verify delivery

Inspect the registered generations and migration, then read a historical assignment and append a new fixture. In a reactor or reducer, `context.eventType.generation.value` is the generation delivered; `context.appendedGeneration` is the generation at append time, or `null` when the kernel does not report it. Check `A/07` becomes aisle `A`, slot `07`, and the reverse preserves the leading zero; verify `route`, `manual` and the unchanged pallet separately. Registration checks adjacency, not whether the transformation preserves meaning. For generation 3 keep the first migration and add a second from 2 to 3. Keep protection declarations on the event properties themselves (see `cratis-chronicle-protect-personal-data`); a rename rule is not a protection declaration.

## Not supported in this SDK

- **Directional and bidirectional value tables:** no value-map builder. Keep the serialized values stable and translate in readers, or have an owning registrar with value-map support register the edge. Do not substitute a constant for a conditional mapping.
- **Additional client generation-validation switch:** the client always asks the kernel to validate the generation chain, so an incomplete chain fails registration. Still verify the complete registered chain and replay fixtures for every edge in both directions.
- **Pinned observer generation:** compatibility delivery does not pin. Annotate the reactor or reducer class with `@GenerationDelivery(EventGenerationDelivery.Pinned)` (`io.cratis.chronicle.observation`) to get each event in the generation its handler declares.. Pinning needs a kernel that supports it. Verify delivery during catch-up and live processing. A pinned reactor whose live and replay handlers use different generations of one event type is rejected.
