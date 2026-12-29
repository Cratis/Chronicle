<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/references/csharp-fluent-shapes.md -->
# Joins, children and variants in a fluent projection in C#


## Joins

```csharp
.Join<CustomerRegistered>(j => j
    .On(m => m.CustomerId)
    .Set(m => m.CustomerName).To(e => e.Name)
    .Set(m => m.CustomerSince).ToEventContextProperty(c => c.Occurred))
```

A join maps the joined event's payload and, with `ToEventContextProperty`, its context, such as when the joined fact occurred.

`On` names the read-model member holding the match value; live joins match the joined event’s source ID by default, or its explicit `UsingKey` value; a root join falls back to the source ID when that value is null. `On` does not rename anything: map each differently named property with `Set`. A join-only event updates existing instances and never creates a root; an independent keyed `From` for the same event can create one. In a child scope, `children.Join<TEvent>()` joins on the child’s `IdentifiedBy` member and takes the same property operations; it has no `On`. Call `IdentifiedBy` before `Join`; otherwise building the projection throws `MissingIdentifiedByPropertyExpressionWhenJoiningWithEvent` at startup.

Root backfill looks up earlier joined events by source ID, not by `UsingKey`. Use source IDs for joins that must work in either event order. If the explicit key differs, create the root with its match value before appending the joined event. Backfill runs after local mappings and can overwrite them, so give each field one owner.

A join-only event that matches no instance is dropped, even with `FromAll`. `.FromAll(a => a.Count(m => m.EventCount).WithUnmatchedJoinFallback())` applies the `FromAll` mappings, not the join's, to an instance keyed by the event source id. It works at the root only, and turning it on replays the projection. When a join-only event does match, counters in `FromAll` start from zero and replace the stored value: do not combine them with join-only event types.

## Children

```csharp
.Children(m => m.Lines, lines => lines
    .IdentifiedBy(l => l.LineId)
    .OrderByDescending(l => l.Quantity)
    .From<LineAdded>(f => f.UsingParentKey(e => e.OrderId).UsingKey(e => e.LineId))
    .RemovedWith<LineRemoved>(r => r.UsingParentKey(e => e.OrderId).UsingKey(e => e.LineId)))
```

| Method | Effect |
|---|---|
| `IdentifiedBy(c => c.Id)` | The child member that holds the identity. |
| `Prepend()` | New children first. |
| `OrderBy(c => c.P)`, `OrderByDescending(c => c.P)` | Keep sorted as children are added; one ordering per collection. |
| `FromEventProperty<TEvent>(e => e.Item)` | The child is a value already on the event. |
| `Join<TEvent>(j => j.Set(...))` | Matches the joined event's source id to the `IdentifiedBy` member; there is no `On`. To join on another child member (a `ProductId`), use `[Join<TEvent>(on: ...)]` on the child type. |
| everything in the shared scope table | `From`, `Join`, `RemovedWith`, `RemovedWithJoin`, nested `Children`, `Nested`, `FromEvery`. |

Without `UsingParentKey` the event source id selects the parent. Two child operations exist inside a root `From` callback:

- `AddChild(m => m.Tags, e => e.Tag)` appends an event property to a collection of primitive values; no identity is needed and repeated values are added again.
- `AddChild<TChild>(m => m.Items, c => c.IdentifiedBy(i => i.Id).UsingKey(e => e.ItemId).FromObject(e => e.Item))` adds an object carried on the event as an identified child.

## Nested objects

```csharp
.Nested(m => m.Hold, hold => hold
    .From<OrderHeld>()
    .ClearWith<OrderReleased>())
```

`Nested` projects one optional object on a nullable member. `From` creates or updates it; `ClearWith<TEvent>()` sets the member back to null and can be repeated. Inside a child scope, give the nested `From` the child's key with `UsingKey`. A join inside a nested object of a child item updates every item, in every parent, whose nested `On` member holds the joined event's key. Older kernels do not run such a join: keep it on the item itself there.

## Removal

| Call | Effect |
|---|---|
| `RemovedWith<TEvent>()` | Remove the instance (root) or child whose key is the event source id. |
| `RemovedWith<TEvent>(r => r.UsingKey(e => e.Id))` | Key from the event; also `UsingKeyFromContext`, `UsingCompositeKey`, `UsingConstantKey` and the parent-key methods. |
| `RemovedWithJoin<TEvent>()` in a child scope | Remove the matching child from every parent, for an event of the child's own source. Accepts the key methods. |

`RemovedWithJoin` at root removes nothing: the client logs a warning and leaves it out of the definition it sends. To remove a root on an event of another source, use `RemovedWith<TEvent>` with `UsingKey` on the event property that holds the root's key.

## Variants

```csharp
public class OpenOrderProjection : IProjectionFor<OpenOrder>
{
    public void Define(IProjectionBuilderFor<OpenOrder> builder) => builder
        .VariantOf<OrderStage>(m => m.Id)
        .EntersOn<OrderPlaced>();
}
```

One projection per variant, all naming the same identity type. The entering event creates the variant and removes the entity from the other variants of the group; other mapped events are update-only.
