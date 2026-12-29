<!-- cratis-ai-managed: skills/cratis-chronicle-protect-personal-data/references/csharp.md -->
# C#: Protect technician contact details

## Contents

- Classify the event and its destination
- Supply policy when annotations are unavailable
- Query after authorization
- Erase and verify under the provisioning fence
- Not supported in this SDK

Use the `Cratis.Chronicle` client with an `IEventStore` bound to the intended store and namespace. Register events and projections through normal client discovery. The examples use opaque IDs; never put a contact number in a route, reason, schema annotation or log.

## Classify the event and its destination

```csharp
using Cratis.Chronicle;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Concepts;

[PII("Call the assigned technician")]
public record ContactNumber(string Value) : ConceptAs<string>(Value);

[EventType]
public record TechnicianAssigned([Subject] Guid TechnicianId, ContactNumber Number,
    [PII("Address for shift notices")] string Email);

[FromEvent<TechnicianAssigned>]
public record OrderContact(Guid Id, [Subject] Guid TechnicianId, ContactNumber Number,
    [PII, ComplianceDetails("Address for shift notices")] string Email);
```

Here an order owns the history, but the technician owns the contact data. `[Subject]` works on a property or its matching record parameter. With no explicit or declared event subject the event source ID is the default. An explicit append subject wins: `var result = await eventStore.EventLog.Append(orderId, assignment, subject: technicianId);`. Check `result.IsSuccess` before treating the assignment as recorded. For a reactor that supplies the owner for returned side-effect events, implement `ICanProvideSubject` on the reactor (`public Subject GetSubject() => technicianId;`). For typed model release the fallback after `[Subject]` is `Id`.

- Mark a class (concept or value object) only if every use is personal. Otherwise mark just the personal property or constructor parameter. Mark destinations separately, including reducer result types. Inspect both registered schemas and test a synthetic value at rest and after release.
- Marking a nested member protects that member. Marking a collection property (e.g. `[PII] string[] ContactNumbers`) protects the whole collection, precluding element indexing; erasure empties it. To retain other members, mark the personal members of a concrete item type instead.
- Edge case, dictionaries and polymorphic values: protection follows the members the registered schema declares and classifies, so prefer a concrete value object with declared members for personal data. A dictionary is protected in one of two ways: classifying the dictionary property itself protects the whole dictionary as one value, with no separate classification of its entries, while an unclassified dictionary property protects individual entry values only if the registered schema classifies the value type (for example a `[PII]` concept as the value). A polymorphic value may lack the declared members needed to classify its personal fields, and a schema reference that cannot be resolved contributes no classification of its own: only a classification declared on the referring property still applies. Inspect the registered schema before relying on any of these.
- Details default to empty and document purpose, not key selection. Nonempty resolved `[ComplianceDetails]` takes precedence; otherwise the first nonempty PII details on the property, matching parameter, declaring type or property type win, in that order.
- `[PII(SpecialCategory = SpecialCategory.Health)]` classifies Article 9 data. Alternatives are `RacialOrEthnicOrigin`, `PoliticalOpinions`, `ReligiousOrPhilosophicalBeliefs`, `TradeUnionMembership`, `Genetic`, `Biometric`, `SexLifeOrSexualOrientation`; default `None`. `[PII(Criminal = true)]` classifies conviction/offense data; `[PII(OperationalSecret = true)]` classifies personal data that is also a secret. Both flags default to false. These flags are not emitted as schema metadata and add no protection layer.
- For a **non-personal** secret use `[Encrypted]` (`Cratis.Chronicle.ProtectedValues`, like `EncryptionScope`) on a property, parameter or class instead. Its default `EncryptionScope.Subject` uses a separate non-erasable-by-PII key; `[Encrypted(EncryptionScope.Namespace, details: "Authenticate the dispatch integration")]` shares a key within the store namespace; `EncryptionScope.Global` shares across the installation. Details default to empty. Never combine with PII on the same value.
- Adding protection metadata to an existing generation protects future writes only. Removing or changing existing protection metadata in place is refused. Review earlier plaintext and other writers before rollout.
- A `[PII]` or `[Encrypted]` property that has a default value needs a kernel with precise event type schemas. An older kernel gets the event type without that property's protection and can store its values in plain text; the client warns at startup and names the event type and properties. Upgrade the kernel before writing such events. An older client may not warn, so inspect the registered schema.

## Supply policy when annotations are unavailable

The normal ASP.NET Core `AddCratisChronicle` setup already includes compliance. When configuring services separately, `services.AddCompliance()` (namespace `Microsoft.Extensions.DependencyInjection`) registers the built-in PII type and property provider. For an external type, make an implementation discoverable for the relevant provider interface. Its `CanProvide` must select only the intended type or property; `Provide` supplies the classification and rationale. For example, for an unannotatable payload `ImportedContact` with a personal `Pager` property:

```csharp
public sealed class PagerPolicy : ICanProvideComplianceMetadataForProperty
{
    public bool CanProvide(System.Reflection.PropertyInfo property) =>
        property.DeclaringType == typeof(ImportedContact) && property.Name == nameof(ImportedContact.Pager);

    public ComplianceMetadata Provide(System.Reflection.PropertyInfo property) =>
        new(ComplianceMetadataType.PII, "Reach the on-call technician");
}
```

For an always-personal external concept implement `ICanProvideComplianceMetadataForType` instead (`bool CanProvide(Type type) => type == typeof(ExternalPagerNumber);`, `ComplianceMetadata Provide(Type type) => new(ComplianceMetadataType.PII, "Reach the technician");`). Verify the generated schema rather than assuming a provider was discovered.

Confidentiality has its own pair of discovered providers, for a non-personal secret on a type you cannot mark `[Encrypted]`: `ICanProvideSecurityMetadataForType` and `ICanProvideSecurityMetadataForProperty` (`Cratis.Chronicle.Confidentiality`, with `SecurityMetadata` and `SecurityMetadataType`; `[Encrypted]` is not there), with the same `CanProvide`/`Provide` shape, returning `new SecurityMetadata(SecurityMetadataType.EncryptedSubject, "Authenticate the dispatch integration")`. `EncryptedNamespace` and `EncryptedGlobal` select the wider key scopes. Never let a compliance provider and a security provider both classify the same value.

## Query after authorization

```csharp
var contact = await eventStore.ReadModels.GetInstanceById<OrderContact>(orderId);
var contacts = await eventStore.ReadModels.GetInstances<OrderContact>();
// For single-owner instances obtained from a raw collection, cache or Watch:
var released = await eventStore.ReadModels.Release(rawContact);
var releasedBatch = await eventStore.ReadModels.Release<OrderContact>(rawContacts);
```

Prefer managed queries for joins: Chronicle keeps `__subject` and per-property `__subjects` with stored ciphertext. Do not declare these on the DTO. A reconstructed typed instance cannot recover lost per-property owners. Do not release a joined DTO under one person's key. Check two subjects independently, including after a rebuild.

`Release` is best-effort, not authorization or an integrity check. Plaintext passes through; missing schema metadata or an error response can leave the original instance unchanged. Transport or materialization can throw. An erased string is empty; a wrong key can also empty a property. Never cache or export the released result as though key deletion could retract it.

## Erase and verify under the provisioning fence

After approval, pause affected writes. In a disposable test, use a known synthetic value and keep an unaffected control. Outside command decision logic:

```csharp
await eventStore.PII.DeleteEncryptionKeyFor(technicianId.ToString());
var history = await eventStore.EventLog.GetFromSequenceNumberWithErasedProperties(
    EventSequenceNumber.First, orderId);
var erasedPaths = history.SelectMany(entry => entry.Context.ErasedProperties);
```

Check the expected field paths on the affected event and query the view afresh; confirm the control still releases. The read optionally takes `filterEventTypes` as well as `eventSourceId`; omit the source only when the wider read is intended. Erasure fences new provisioning, removes the key, evicts cached keys and removes associated uniqueness claims across registered non-system stores in the namespace for an application store. Discovery and permission must cover the targets. `DeleteEncryptionKeyFor` throws when any erasure step fails. A call that returns means the configured key storage completed its erasure operations without a reported failure; it is not by itself proof of a confirmed erasure, because a storage backend without fencing guarantees (a standalone MongoDB server, for example) erases without the confirmation step. Where confirmation matters, run key storage on a backend that provides it (a MongoDB replica set) and verify the result as described here. The kernel collects the failures of an erasure that started but did not complete in every event store as `EncryptionKeyErasureIncomplete`; the call can also fail before any deletion, when permission or coverage of the target stores is not established, or with a single refusal outside that collection. Treat every failed call as an unconfirmed erasure, whatever its cause: resolve the cause and repeat the same call. Do not report document deletion or coverage of forwarded copies, other namespaces or recoverable backups.

After erasure the stored event remains in the log and is still returned by reads. Each protection boundary whose key was erased comes back as the JSON default of its schema type:

| Protection boundary | Released JSON |
| --- | --- |
| String | empty string |
| Non-nullable number or boolean | `0` or `false` |
| Nullable number or boolean | `null` |
| Collection protected as a whole | empty collection |
| Object protected as a whole | empty object |

The boundary is where the classification sits, not the C# type. A value object classified on its members keeps its outer shape, and each classified member follows its own row; only a container protected as one value is emptied. These are JSON defaults, not typed values, so a typed read of an erased event can throw, and not only for containers: a scalar whose C# type has no representation for the default fails too. A protected `Guid`, date or other formatted value is a JSON string and comes back as `""`, which the .NET deserializer rejects, and an emptied object or collection may not fit its C# type. The erased-properties read materializes typed `Content` the same way, so it can throw on the same event. Prefer `string` or string-backed concepts for protected members, and test a typed read of an erased event for every protected member type. An ordinary read cannot tell these from genuine values, so never treat a `0`, `false` or empty value on a protected member as a business fact. Where the difference matters, use the erased-properties read above.

`ErasedProperties` is also available directly on each returned `AppendedEvent`. Paths use JSON/schema names, dotted members and bracketed indices, such as `profile.name` or `contacts[0].email`; a protected whole container reports only its boundary (`contacts`). Dictionary keys are not escaped, so a path such as `contacts.work.email` can mean a literal `work.email` key rather than nested members; do not treat paths as unambiguous field addresses, and treat them as potentially sensitive because they can contain dictionary keys. `Content` still holds the released defaults with no markers. The paths describe the current `Content` only, never `OriginalContent`. On a server without this read the call throws an `RpcException` (`StatusCode.Unimplemented`) instead of returning an empty list.

While the subject is fenced, appending a protected personal value for it is refused; the kernel names this refusal `EncryptionKeyErased`. No replacement key is created and nothing is stored blank. Both failure names are kernel names used in the product documentation; the C# client has no exception types for them and kernel logs are not promised to carry them, so do not catch by type or match on message text. A fence refusal normally returns an unsuccessful result (`IsSuccess` false, the kernel's message in `Errors`), but an unsuccessful result or an exception does not by itself prove a refusal. `result.Errors.Contains(AppendError.AppendOutcomeUnknown)`, a timeout or a dropped connection means the append may have committed, and it may still be executing after the caller has given up. Reading the event source's events for the attempt's correlation ID can confirm a commit, but a read that finds nothing is not proof that nothing was or will be written, so retrying on a negative read alone can duplicate the event. Make the attempt repeatable instead: append with `EventLog.AppendOnce(eventSourceId, @event, idempotencyKey, ...)`, keep the `IdempotencyKey` chosen for the original attempt, and retry with that same key. A repeat of an append that did commit writes nothing and reports it through `result.Outcome` (`AppendOutcome.AlreadyAppended`, or `AppendOutcome.AlreadyAppendedAfterErasure` when that event has since been erased; `result.WasAlreadyAppended` is true for both). `AppendOnce` throws `IdempotentAppendsNotSupported` before sending anything when the key cannot be honored. The refusal message contains the subject identifier, so keep it out of user-facing responses.

Only after independent approval for **future** personal data: `await eventStore.PII.AllowNewEncryptionKeyFor(technicianId.ToString());`. Never do this automatically on refusal to provision. A new key cannot release earlier ciphertext.

To redact event content instead, use `await eventStore.EventLog.Redact(sequenceNumber, reason);` or `await eventStore.EventLog.Redact(orderId, reason, typeof(TechnicianAssigned));`. Omitting the type filter on the latter targets the entire source. Redaction removes event content and retained causation property values, not the subject's key. The stored event keeps its position and becomes an `EventRedacted` marker (`Cratis.Chronicle.Events`). To clear derived state, add an `EventRedacted` handler to the reducer or reactor that already handles the original event type; a reducer returns `null` to remove the model. Then verify the removal. The marker, what it keeps and the observer rules are in the history reference of `cratis-chronicle-record-event`.

## Not supported in this SDK

- PII on an `EventSourceId` type: use an opaque surrogate and a separately marked property. Erasable geospatial converter values are not supported either: omit personal coordinates or model erasable scalar fields separately.
- No strict option on `IReadModels.Release`: if all-or-nothing verification is required, use the compliance service contract with `ReleaseRequest.Strict = true`, require the strict response echo and reject errors; `FailedProperties` identifies the first failing path, not every failure. Intentional erasure is not a strict error.
- No append-time SDK option to omit retained causation values. The ASP.NET Core client records each request's path, query string and route values as causation by default. When URLs can carry personal data, set `Cratis:Chronicle:CausationRequestDetails` to `RouteTemplateOnly`, which stores only the method and the matched route template. The template is known only after routing: also set `UseAutomaticMiddleware` to `false` and call `app.UseCratisChronicle()` after routing, authentication and authorization, otherwise only the method is stored. An older client ignores the setting silently, so check a stored event. To retain no causation values at all, set kernel `events.causationPropertyRetention` to `Omit` (default `Retain`) for subsequent writes. Subject erasure does not scrub old causation values; handle them through separately authorized redaction.
