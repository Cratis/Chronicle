<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/csharp-model-bound-shapes.md -->
# Joins, children and variants as attributes in C#

## Contents

- Joins
- Children
- Nested objects and clearing
- Removal
- Variants


## Joins

`[Join<TEvent>(on, eventPropertyName)]` on a member copies a value from an event of another event source. `on` names the read-model member that holds the other source's id; the joined event is matched by its event source id. `eventPropertyName` defaults to the member's name.

```csharp
[FromEvent<OrderPlaced>]
public record OrderWithCustomer(
    [Key] Guid Id,
    Guid CustomerId,
    [Join<CustomerRegistered>(on: nameof(CustomerId), eventPropertyName: nameof(CustomerRegistered.Name))]
    string CustomerName);
```

- A join never creates an instance; it fills instances that exist and resolves stored joined events when the instance is created later.
- Without `on` at the root the annotated member itself is the join key; inside a child the child's identity is.
- Repeat `[Join<>]` per member and per event type; a later joined event of the same type updates every matching instance.

## Children

For a polymorphic collection such as `IEnumerable<ILine>`, mark the sole concrete implementation `[Cratis.Serialization.DerivedType("parcel", typeof(ILine))]`. Chronicle discovers its key and mappings and writes its discriminator. With zero or multiple implementations it retains the declared item type; use a concrete collection when the projection needs implementation-specific mappings.

`[ChildrenFrom<TEvent>(key, identifiedBy, parentKey)]` on a collection member adds or updates an item.

| Parameter | Meaning | Default |
|---|---|---|
| `key` | Event property that identifies the child | event source id |
| `identifiedBy` | Child member that holds the identity | the child's `[Key]` member, then `Id`, then a member named like `key` |
| `parentKey` | Event property that selects the parent instance | the first event property whose type matches the parent's `Id` type (excluding the child key), else the event source id |
| `CompositeKey = new[] { ... }` | Several event properties form the child identity, mapped to the same paths in the child's key object | none |
| `Prepend = true` | Insert new children first | append |
| `OrderBy = nameof(Child.P)` / `OrderByDescending` | Keep the collection sorted as children are added | append |

```csharp
[FromEvent<OrderPlaced>]
public record OrderWithLines(
    [Key] Guid Id,
    string Reference,
    [ChildrenFrom<LineAdded>(key: nameof(LineAdded.LineId), parentKey: nameof(LineAdded.OrderId))]
    [RemovedWith<LineRemoved>(key: nameof(LineRemoved.LineId), parentKey: nameof(LineRemoved.OrderId))]
    IEnumerable<OrderLine> Lines);

public record OrderLine(
    [Key] Guid LineId,
    Guid ProductId,
    int Quantity,
    [Join<ProductListed>(on: nameof(ProductId), eventPropertyName: nameof(ProductListed.Title))] string ProductTitle);
```

- State `parentKey` whenever the event carries more than one property of the parent's id type, or the parent id member is not named `Id`.
- Attributes on the child type are processed too: property mappings, counters, joins, and a class-level `[FromEvent<TEvent>(parentKey: ...)]` for events that update an existing child by AutoMap.
- One ordering per collection. Ordering places new children only; updating a child never moves it. Equal sort values fall back to the child identity, ascending.
- Use the same `CompositeKey` paths in the same order on every declaration for the collection, including `[RemovedWith]`.

## Nested objects and clearing

`[Nested]` on a nullable member projects one optional object. The nested type carries its own `[FromEvent<>]` (create or update) and `[ClearWith<>]` (set the parent member back to null).

```csharp
[FromEvent<OrderPlaced>]
public record OrderWithHold([Key] Guid Id, string Reference, [Nested] Hold? Hold);

[FromEvent<OrderHeld>]
[ClearWith<OrderReleased>]
public record Hold(string Reason);
```

A join inside a nested object of a child item updates every item, in every parent, whose nested `on` member holds the joined event's key. Older kernels do not run such a join: keep it on the item itself there.

Repeat `[ClearWith<>]` for several clearing events. Use a child collection instead when the parent holds several independently identified items.

## Removal

| Attribute | Where | Effect |
|---|---|---|
| `[RemovedWith<TEvent>]` | read-model type | Delete the instance whose key is the event source id. |
| `[RemovedWith<TEvent>(key: nameof(TEvent.Prop))]` | read-model type | Delete the instance the event property names. |
| `[RemovedWith<TEvent>(key, parentKey)]` | collection member or child type | Remove one child; the parent stays. `parentKey` defaults to the event source id here. |
| `[RemovedWith<TEvent>(CompositeKey = ...)]` | collection member | Remove a child with a composite identity. |
| `[RemovedWithJoin<TEvent>(key)]` | collection member or child type | Remove the matching child from every parent that holds it, for an event of the child's own source. `key` defaults to the event source id. |
| `[RemovedWith<TEvent>(detach: true)]` | graph node | Delete the node together with its edges. |

```csharp
public record Catalogue(
    [Key] Guid Id,
    [ChildrenFrom<LineAdded>(key: nameof(LineAdded.ProductId), parentKey: nameof(LineAdded.OrderId))]
    [RemovedWithJoin<ProductDelisted>]
    IEnumerable<CatalogueEntry> Entries);

public record CatalogueEntry([Key] Guid ProductId, int Quantity);
```

Repeat `[RemovedWith<>]` when several events end the lifetime. `[RemovedWithJoin]` works on a collection member or child type; on the root read-model type it removes nothing and the client and kernel log a warning. To remove a root on an event of another source, use `[RemovedWith<TEvent>(key: nameof(TEvent.Prop))]` with the property that holds the root's key.

## Variants

Variants are separate read models for mutually exclusive stages of one identity. Entering one variant removes the entity from the others in the group.

```csharp
public class OrderStage;

[VariantOf<OrderStage>]
[EntersOn<OrderPlaced>]
public record OpenOrder([property: Key] Guid Id, string Reference);

[VariantOf<OrderStage>]
[EntersOn<OrderShipped>]
public record ShippedOrder([property: Key] Guid Id, string Reference, string Carrier);

[GlobalFor<OrderStage>]
public record OrderStageShared([property: SetFrom<ReferenceChanged>] string Reference);
```

- `[VariantOf<TIdentity>]` groups the variants; the identity type is only a marker. Every variant needs a key and an `[EntersOn<TEvent>]`; `[EntersOn<TEvent>(key: ...)]` when the key is an event property.
- Only the entering event creates a variant. Every other mapped event is update-only and cannot recreate an instance that moved on.
- Map an updating event with the usual `[SetFrom<TEvent>]` or `[FromEvent<TEvent>]`. It becomes a join on the variant key that is also resolved from stored history when the entering event creates the variant, so an update appended earlier still fills its member.
- An explicit `[Join<TEvent>]` on a non-entering event keeps the event source id as key and its own `On` (the member's name unless `on:` is set); write `on: nameof(Id)` to match the variant key. Its mappings win over conflicting `From` mappings.
- `[GlobalFor<TIdentity>]` declares mappings shared by all variants; every variant must have the mapped member.
