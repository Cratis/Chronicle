<!-- cratis-ai-managed: skills/cratis-chronicle-protect-personal-data/references/typescript.md -->
# Protect a technician's contact details in Node

Names are illustrative. Use the server SDK `@cratis/chronicle` and the runtime field types from `@cratis/fundamentals`. Load these classes before artifact discovery, or include the event in your `clientArtifactsProvider.eventTypes` and the destination in `readModels`. Obtain `store` with `await client.getEventStore(storeName, namespace)` for the intended tenant. Compliance needs no separate registration.

## Declare both schemas and the subject

```ts
import { eventType, fromEvent, pii, subject } from '@cratis/chronicle';
import { field } from '@cratis/fundamentals';

@eventType()
class DispatchContactRecorded {
    @subject() @field(String) technicianId!: string;
    @pii('Call the assigned technician') @field(String) phone!: string;
}

@fromEvent(DispatchContactRecorded)
class DispatchContact {
    @subject() @field(String) technicianId!: string;
    @pii('Call the assigned technician') @field(String) phone!: string;
}
```

Apply the same destination annotations on a reducer output class. For a mixed nested object, mark the personal fields inside the nested class and use `@field(NestedClass)` at its use site. If the *whole type* is personal, decorate the class instead. For example:

```ts
import { ConceptAs } from '@cratis/fundamentals';

@pii('Call the assigned technician')
class ContactNumber extends ConceptAs<string> {
    constructor(value: string) { super(value); }
}
// On both event and model, instead of the directly marked phone field:
// @field(ContactNumber) phone!: ContactNumber | string;
```

Details default to the empty string; supply purpose, not data. Keep the event source ID opaque and unclassified. For a retained operational secret **instead** of PII, mark the property or class with `@encrypted()` from `@cratis/chronicle` (subject scope). Choose `@encrypted(EncryptionScope.Namespace, 'Device credential')` for a shared namespace key, or `EncryptionScope.Global` only for an installation-wide key. Do not stack the two policies: a field or type carrying both fails schema generation with `PIIAndEncryptedCombinedNotSupported`. Neither marker is allowed on an `eventSourceId` member (`PIINotSupportedOnEventSourceId`, `EncryptedNotSupportedOnEventSourceId`); the source ID is stored in clear.

```ts
const event = Object.assign(new DispatchContactRecorded(), { technicianId, phone });
const result = await store.eventLog.append(orderId, event);
if (!result.isSuccess) throw new Error('Contact was not recorded');
```

The order identifies the history; the populated `@subject()` property identifies the person. Without a subject the source ID is used. To supply the person from trusted context instead, pass `{ subject: technicianId }` as the third append argument; it wins over the decoration.

## Read after authorization

- **Managed query:** `await store.readModels.findInstanceById(DispatchContact, orderId)` returns a typed instance or `null`; a third argument can select a session. For reducer-backed models, `getSnapshotsById` performs SDK-side release when the registered schema has top-level compliance metadata. Verify actual storage and the authorized fresh read independently.
- **Typed single-owner instances:** `await store.readModels.release(DispatchContact, instance)` returns a released instance using the annotated subject property, falling back to `id`; missing both fails. For multiple such instances use `await store.readModels.releaseMany(DispatchContact, instances)` (parallel individual releases, not one transaction).
- **Raw stored document, especially a mixed-owner projection:** `await store.readModels.releaseDocument(DispatchContact, storedDocument)` returns a new plain object containing only schema-declared data. Keep `__subject` and `__subjects` on the input. Each top-level property override owns its entire subtree; absent an override, the stored default applies. Without either, the value is copied unchanged, **not** released under `id` or the decorated property. Do not convert to a typed instance first. Handle release failures without logging payloads; a successful response alone does not prove every field decrypted.

## Inspect policy while testing registration

Import the following helpers from `@cratis/chronicle`. For `const p = DispatchContact.prototype`, `hasPIIMetadata(p, 'phone')` tests the field marker and `getPIIMetadata(p, 'phone')` reads its metadata or `undefined`. `isPII(ContactNumber)` and `getTypePIIMetadata(ContactNumber)` inspect a type marker. `ComplianceMetadataResolver.hasMetadataFor(p, 'phone')`, `.getMetadataFor(p, 'phone')` and `.getMetadataForType(ContactNumber)` provide the presence test and metadata arrays for properties and types respectively. `hasSubjectMetadata(p, 'technicianId')` checks the property; `getSubjectPropertyName(DispatchContact)` finds the declared subject name. These inspect declarations, not ciphertext or effective storage protection.

## Erasure, restart and alternatives

- With approval, `await store.pii.deleteEncryptionKey(technicianId)` erases the subject's key; it does not remove the event. Verify with fresh reads of this and a control subject; do not treat an empty phone as proof of complete erasure.
- Only for a separately approved new lifecycle, `await store.pii.allowNewEncryptionKeyFor(technicianId)` lifts the fence for future provisioning. It cannot restore previously protected values.
- To redact event content rather than destroy a subject key, use `await store.eventLog.redact(result.sequenceNumber, reason)` or `await store.eventLog.redactForEventSource(orderId, reason, [DispatchContactRecorded])`. Omitting the type list targets the source without a type filter. Do not put personal values in the reason.

Read erased property paths with `getFromSequenceNumberWithErasedProperties` on the event sequence. Do not infer erasure from empty values: empty erasure metadata is not proof that nothing was erased.

## Not supported in this SDK

- Custom compliance metadata providers: use the property/type decorators and verify the registered schema instead.
- Per-append causation property retention policy: configure `events.causationPropertyRetention` on the kernel (`Omit` rather than `Retain` for future causation property values). Handle historical and downstream copies separately. To keep only request URLs out, pass `causationRequestDetails: 'routeTemplateOnly'` to each `withRequestCausation` call; its default stores the path and query string.
