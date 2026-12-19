<!-- cratis-ai-managed: skills/cratis-arc-expose-query/references/csharp-filters.md -->
# Filters, renderers and interceptors in C#

## Contents

- Chronicle-backed read models
- Query filters
- Renderers
- Read-model interceptors


## Chronicle-backed read models

`[ReadModel]` makes a type queryable through Arc. It does not make Chronicle maintain it; a projection or reducer does that and writes the instances to the read-model store.

The stored instances follow the events with no bound on delay, and an Arc C# command has no setting to wait for them. For data a screen's own commands change, return an observable query. `cratis-platform-deliver-slice`, `references/eventual-consistency.md`, covers the other readers.

Default: query the stored collection through the storage provider, exactly as above (`IMongoCollection<T>` with `AsQueryable()`, `FindByIdAsync` or `Observe()`). This gives filtering, sorting, paging and live updates in the database. Arc's Chronicle integration releases protected (encrypted or personal) values on the way out through its built-in read-model interceptor, so the query needs no release code.

Use `Cratis.Chronicle.ReadModels.IReadModels` when the read must go through Chronicle instead:

| Call | Returns | Use when |
| --- | --- | --- |
| `GetInstanceById<T>(key)` | One instance | The read model is passive (not stored) and the answer must reflect every appended event, or the store must stay hidden |
| `GetInstances<T>()` | Every instance | A small set, a report or a diagnostic |
| `Materialized.GetInstances<T>(skip, take)` | A stored window | Store-agnostic skip/take without filtering or sorting |
| `Observe<T>(filter?)` | `ISubject<IEnumerable<T>>` of whole collections | A live list that must not depend on the store type; the filter runs in the client and nothing is paged |
| `Materialized.ObserveInstances<T>(skip, take)` | `IObservable<IEnumerable<T>>` | A live skip/take window; wrap it in a subject to return it from a query |
| `Watch<T>()` | `IObservable<ReadModelChangeset<T>>` | Reacting to individual changes rather than serving a list |
| `GetWatcherFor<T>()` | `IReadModelWatcher<T>` | Holding the watcher itself, to start and stop observation explicitly |
| `GetSnapshotsById<T>(key)` | The instance's history | Showing how one instance changed over time |
| `Release(instance)` / `Release(instances)` | Released copies | Data read straight from storage outside an Arc query |

```csharp
public static ISubject<IEnumerable<ParkingPermit>> LivePermits(IReadModels readModels) =>
    readModels.Observe<ParkingPermit>();
```

Collection observation requires a stored projection- or reducer-backed model; passive and event-sequence targets cannot be observed this way. Chronicle has no general query language over read models. When a read needs a field search, first consider a read model keyed for that read; otherwise query the store directly.

## Query filters

A filter runs before the query method, for snapshots and once when a subscription opens. Arc discovers implementations; resolve dependencies through the constructor.

| Interface | Runs | Use for |
| --- | --- | --- |
| `IAvailabilityQueryFilter` | First | Feature availability for the caller |
| `IAuthorizationQueryFilter` | Second | An access decision that must precede validation |
| `IQueryFilter` | Last | Cross-cutting validation or preconditions |

```csharp
using Cratis.Arc.Authorization;
using Cratis.Arc.Queries;

public class RequireTenant(ICurrentPrincipalAccessor principals) : IAuthorizationQueryFilter
{
    public Task<QueryResult> OnPerform(QueryContext context) =>
        Task.FromResult(principals.Current?.HasClaim(claim => claim.Type == "tenant") == true
            ? QueryResult.Success(context.CorrelationId)
            : QueryResult.Unauthorized(context.CorrelationId));
}
```

Read the caller through an injected `ICurrentPrincipalAccessor` (`Cratis.Arc.Authorization`). Do not use `QueryContext.AuthorizedPrincipal`: it is set only when scheme authentication selected a different principal and is otherwise `null`, so a check on it denies ordinary callers. Return `QueryResult.Success(...)` to continue, `QueryResult.Unauthorized(...)` to deny (403), and `QueryResult.WithValidationError(correlationId, member, message)` to reject input (400). Built-in filters already cover availability, the query's `[Authorize]`/`[Roles]`/`[AllowAnonymous]` declarations, DataAnnotations on parameters, and FluentValidation validators.

With the availability integration configured, `[Available<PermitServiceOnline>]` gates the read model using an application `AvailabilityBlock`, not an authorization policy. For admission require a policy with `[Authorize(Policy = "permit-read")]`, opt a deliberately public query out with `[AllowAnonymous]`, or restrict the query with `[Roles("PermitInspector")]` from `Cratis.Arc.Authorization`. Admission is decided once per operation: each hub subscribe is its own operation with its own receipt time, and a policy admits that new subscription only, never ending a stream that is already open. Time-based admission rules: `cratis-arc-authorize-request` (where installed); ending an open stream: Emission guards below. For local validation put `[StringLength(40)]` on `string text`. For a whole-argument rule on `Search(string text, IMongoCollection<ParkingPermit> collection)`, put this model and validator in the read model assembly:

```csharp
public record ParkingPermitSearchParameters(string Text);
public class PermitSearchValidator : QueryValidator<ParkingPermitSearchParameters>
{
    public PermitSearchValidator() => RuleFor(p => p.Text).NotEmpty();
}
```

Import `FluentValidation` for the rule extensions. Arc matches `{ReadModelName}{QueryName}Parameters` or `{QueryName}Parameters` by caller-argument names and types, not by DI parameters. Missing members receive type defaults, not the method's optional defaults. Without a matching model, individual argument validation does not enforce cross-field rules.

## Renderers

A renderer turns a provider-owned query object into the page and total. The built-in one handles `IQueryable<T>`. Add one only for a provider type the framework cannot page.

```csharp
public class PermitSearchRenderer : IQueryRendererFor<PermitSearch>
{
    public QueryRendererResult Execute(PermitSearch query, QueryContext queryContext)
    {
        var total = query.Count();
        var sorted = query.Sort(queryContext.Sorting);
        var items = queryContext.Paging.IsPaged
            ? sorted.Page(queryContext.Paging.Skip, queryContext.Paging.Size)
            : sorted.ToList();
        return new QueryRendererResult(total, items);
    }
}
```

`PermitSearch` and its operations are provider-specific here: count the restricted selection, then sort it and page only if paging was requested. Implement `IQueryRendererFor<T>` for one query type only. When a renderer throws inside `IQueryPipeline`, an exception type that implements `IValidationFailure` becomes a validation error and any other exception becomes a failed result. A non-streaming HTTP response reports the validation error as 400; a single-query SSE or WebSocket request receives the validation result on the stream. Do not rely on this conversion for a controller query. The query method must still return a discovered shape for the generated endpoint; a custom provider type suits controller queries and `IQueryPipeline` callers.

## Read-model interceptors

`IInterceptReadModel<T>` transforms each instance of `T` before delivery: one-shot results, observable snapshots and every stream emission. Use it to enrich, normalize, mask or decrypt. Arc discovers it; it can also be registered as a service.

```csharp
public class NormalizeZoneName : IInterceptReadModel<ParkingPermit>
{
    public Task<ParkingPermit> Intercept(ParkingPermit readModel) =>
        Task.FromResult(readModel with { Zone = new(readModel.Zone.Value.ToUpperInvariant()) });
}
```

Return a replacement; items in a collection can be intercepted concurrently, so injected collaborators must be thread-safe. Do not rely on the order of several interceptors for one model. A failing interceptor fails the result; the raw value is never sent. When the hub diffs snapshots, it compares each intercepted item with the same item in the previous admitted snapshot: the same instance is unchanged; otherwise it uses the type's own `Equals` when the type overrides it (records do), else the serialized JSON. A field that changes on every emission, such as a value derived from the clock, makes the item differ each time, so every change set the hub computes lists it as `replaced`; deliver the stable input (such as a timestamp) and derive the changing value on the client. When an emission after the first is an `ObservedCollection<T>` whose `Changes` is set, the change set comes from the items it names instead; with `Changes` null the hub diffs as above. For an ordered query with `transferMode: "delta"`, the hub sends the full snapshot instead whenever the change set cannot reproduce the new order.

Interception runs wherever Arc processes the result: model-bound queries, ordinary controller GET actions Arc wraps, observable snapshots and each live emission.

- For a wrapped controller GET, Arc picks `IInterceptReadModel<T>` by the type the action actually returns (the element type for a collection), not by the controller. A route that returns a different DTO needs an interceptor for that DTO.
- An action or controller marked `[AspNetResult]` opts out of Arc result processing, so its response gets no envelope and no interceptors. To keep masking on such a route, remove the opt-out or serve the data from a model-bound query.
- Verify the transformed output through every exposed route; a unit test of the interceptor alone does not prove a route applies it.
