<!-- cratis-ai-managed: skills/cratis-chronicle-constrain-append/references/kotlin.md -->
# Constrain an append in Kotlin

## Reserve and release a property

Names are illustrative. Declare the claim on the Kotlin **property**, not its backing field. Append with the locker ID as the event source ID. Include every claiming and releasing `@EventType` in the store's artifacts.

```kotlin
import io.cratis.chronicle.constraints.*
import io.cratis.chronicle.events.EventType

@EventType
data class CodeAssigned(@Unique(id = "PickupCode", message = "Code already assigned") val code: String)

@EventType
data class CodeChanged(@Unique(id = "PickupCode") val replacement: String)

@EventType
@Unique(id = "SealOnce")
class LockerSealed

@EventType
@RemoveConstraint("PickupCode")
@RemoveConstraint("SealOnce")
class LockerEmptied
```

`PickupCode` groups both properties into one case-sensitive rule. Reclaiming a code for the same locker succeeds; changing it releases the previous code. `SealOnce` permits one seal per locker until emptied. The remover releases both rules for that source. Without an explicit ID, a property rule uses the property name and a class rule the simple class name. Use distinct, stable IDs; don't mark two properties of one event with the same ID to express a tuple.

Normal artifact registration registers event types first, dedicated constraints next, then model-bound rules. If managing setup explicitly, after registering the event types call the suspending `store.constraints.registerModelBound(listOf(CodeAssigned::class, CodeChanged::class, LockerSealed::class, LockerEmptied::class))` with the whole participating set.

In a disposable namespace, with distinct source IDs `first` and `second`:

```kotlin
check(store.eventLog.append(first, CodeAssigned("A7")).isSuccess)
val rejected = store.eventLog.append(second, CodeAssigned("A7"))
check(!rejected.isSuccess && rejected.constraintViolations.any { it.constraintId == "PickupCode" })
check(store.eventLog.append(first, LockerEmptied()).isSuccess)
check(store.eventLog.append(second, CodeAssigned("A7")).isSuccess)
```

Branch on `constraintId` (the registered name), not `message`. Each violation carries `details: Map<String, String>`; don't expose raw property values. Static messages substitute `{key}` for keys present in the details on the registering client; without a nonempty override the returned message stands. Distinguish `errors` and `concurrencyViolation` from business-rule conflicts; an unsuccessful result alone doesn't prove the code is taken.

## Define a composite or scoped rule

Use a separate definition for a tuple, case-insensitive comparison or partitioned claims. Here two event shapes claim the same pair:

```kotlin
@EventType data class BayMarked(val zone: String, val label: String)
@EventType data class BayRelabeled(val zone: String, val newLabel: String)

@Constraint(id = "BayLabel")
class BayLabel : IConstraint {
    override fun define(builder: IConstraintBuilder) {
        builder.perEventStreamId().unique { key ->
            key.on(BayMarked::class, BayMarked::zone, BayMarked::label)
                .on(BayRelabeled::class, BayRelabeled::zone, BayRelabeled::newLabel)
                .ignoreCasing()
                .withMessage("Label already assigned in this zone")
        }
    }
}
```

Call `on` once per event type with all properties in comparison order; at least one event type is required. A rule without `on` throws `NoEventTypesAddedToUniqueConstraint`; naming the same event type twice in one rule throws `EventTypeAlreadyAddedToUniqueConstraint`. Prefer references; when mapping by field name use `onWithPropertyName(BayMarked::class, "label")` for one property or `onWithPropertyNames(BayMarked::class, "zone", "label")` for a tuple. All participating classes need `@EventType` or the whole entry can be skipped.

Without scope flags, property claims compete across sources within the namespace and sequence. Set `perEventSourceType()`, `perEventStreamType()` or `perEventStreamId()` before `unique` or `uniqueFor`; they accumulate on the outer builder and each entry snapshots the flags. For a dedicated once-only rule instead of class-level `@Unique`, use e.g. `builder.perEventStreamType().uniqueFor(LockerSealed::class, "Locker already sealed")`. Omit the message for kernel text.

Include the annotated `IConstraint` in discovered artifacts or call the suspending `store.constraints.register(BayLabel())` after event type registration. Without `@Constraint` the instance is ignored; without an explicit ID the registered name is the simple definition class name. Use one named definition per rule.

## Not supported in this SDK

- Retention per value and release by tuple: Kotlin declarations replace the prior value. Have a capable owning service register the retained-value rule instead.
- Builder-side removal: use model-bound removal where the rule fits that form. Multiple distinct releasing event types for one name are not supported (only the first is registered); use one common release fact or delegate registration.
- Mutually exclusive event-type sets: `uniqueFor` emits a single-type entry. Use a shared decision event with an outcome field, or delegate the grouped rule.
- Sequence filtering, including event-log-only rules: the declaration is unrestricted. Delegate registration if filtering is essential.
- Computed message provider: use a static template or format the structured violation at the application boundary.
- Event-driven closure, closure dimensions, payload-derived stream ID, shared close owner and reopening events: register these through a capable owning service; a unique-event rule does not block unrelated subsequent events.
- Public registered-rule lookup, violation kind, per-violation event type/position and typed constraint-index retry metadata: verify enforcement by contention; use the registered ID and available result fields. Don't classify an unknown failure as a retryable index error.
