<!-- cratis-ai-managed: skills/cratis-chronicle-protect-personal-data/references/kotlin.md -->
# Protect personal data in Kotlin

Use the application's connected Chronicle client and select the intended store and namespace with `client.getEventStore(storeName, namespace)`. Use the normal event and projection or reducer registration: the SDK generates schema metadata from annotations. Run append, query, release and erasure calls in a coroutine. Names below are illustrative.

## Mark the event and its destination

```kotlin
import io.cratis.chronicle.Subject
import io.cratis.chronicle.compliance.Pii
import io.cratis.chronicle.events.EventType
import io.cratis.chronicle.readModels.ReadModel
import io.cratis.fundamentals.concepts.ConceptAs

@Pii(description = "Call the technician about an active repair")
data class CallbackNumber(val value: String) : ConceptAs<String> {
    override fun value(): String = value
}

@EventType
data class CallbackAssigned(val technicianId: String, val number: CallbackNumber)

@ReadModel
data class RepairContact(
    val id: String,
    @Subject val technicianId: String,
    val number: CallbackNumber
)
```

Reusing `CallbackNumber` classifies both occurrences. For a one-off field, use `@Pii(description = "Arrange site access") val siteContact: String` on each schema that stores it. Plain constructor parameters, properties and backing fields are supported; `description` defaults to an empty string. In a nested value object, mark just the sensitive property, or mark the class if all its leaves are personal. Do not mark an event source ID; use an opaque surrogate.

For retained secrets **instead of** PII, use `io.cratis.chronicle.confidentiality.Encrypted`, e.g. `@Encrypted(description = "Site entry credential") val accessCode: String`. Its separate confidentiality key defaults to subject scope. Only for deliberately shared keys, set `scope = EncryptionScope.Namespace` or `EncryptionScope.Global` (same package); global spans stores and namespaces. Neither protection belongs on a routing ID, and the two must not reach the same leaf. Registration enforces this: `PiiNotSupportedOnEventSourceId`, `EncryptedNotSupportedOnEventSourceId` and `PiiAndEncryptedCombinedNotSupported`.

## Append and read under the correct subject

```kotlin
store.eventLog.append(repairId, CallbackAssigned(technicianId, number),
    io.cratis.chronicle.eventSequences.AppendOptions(subject = technicianId))
val contact = store.readModels.getInstanceByKey(RepairContact::class, repairId)
```

The append defaults to `repairId` as subject; omit the option only if that ID identifies the person. For a cross-source batch set `subject` on each `EventForEventSourceId` that needs an override. `@Subject` here guides **client-side model release**, not event append. Populate both IDs in the projection or reducer. Authorize before the by-key query; it returns a released model or `null` if absent. Confirm independently that the persisted field is protected.

For an unreleased single-owner instance, use the returned value:

```kotlin
val released = store.readModels.release(storedContact)
val withKnownOwner = store.readModels.release(storedContact, subject = technicianId)
val contacts = store.readModels.releaseMany(storedContacts)
```

An explicit subject wins; otherwise release uses the nonempty `@Subject` property, then `id` (case-insensitive), unwrapping concepts. Without a subject it returns the input unchanged. Batch release maps this resolution over the list in order. Do not assume a typed cache or watch result retained hidden ownership metadata. For multi-owner documents prefer the by-key query; if releasing raw JSON, keep `__subject` and `__subjects` intact and pass the real schema and document: `val releasedJson = store.compliance.release(subjectId, schemaJson, documentJson)`. The latter two arguments default to empty JSON objects, not schema or payload discovery. Never log released values.

## Erase or redact

After approval, `store.compliance.deleteEncryptionKey(technicianId)` erases the subject's PII key, not the repair event or confidentiality key. Check a fresh read and a control subject; do not treat an empty field as proof of erasure or ignore a failed call. Previously released objects and external copies do not change.

For irreversible removal of event content instead, use `store.eventLog.redact(sequenceNumber, reason)` with an `EventSequenceNumber` and `RedactionReason`. To target a source and type use `store.eventLog.redactForEventSource(repairId, reason, listOf(CallbackAssigned::class))`; omitting the type filter targets **all** types on that source. Neither operation erases the technician's key.

## Not supported in this SDK

- Custom compliance metadata providers: express the policy with `@Pii` and its description on supported types or properties.
- Declarative event-field subject inference: pass the owner on append; a model's `@Subject` cannot fix a write under the wrong key.
- Erased-property paths on application event reads: do not infer erasure from an empty value; delegate an erasure-aware read to a supporting service if required.
- Allowing a new encryption key after erasure: keep the fence in place or route a separately approved new lifecycle through a supporting administrative service.
- Per-client causation-property retention: configure `events.causationPropertyRetention` on the kernel (`Omit` for future writes); audit existing metadata separately.
