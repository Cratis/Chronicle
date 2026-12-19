<!-- cratis-ai-managed: skills/cratis-arc-page-query/references/csharp.md -->
# C#: return a collection window

## Default: return the filtered query, not the page

Start with a discovered model-bound collection query and an injected, tenant-scoped collection. Names are illustrative. For a reader authorized for all rows in that collection:

```csharp
using System.Linq;
using Cratis.Arc.Queries.ModelBound;
using MongoDB.Driver;

[ReadModel]
public record Ticket(string Id, string Queue)
{
    public static IQueryable<Ticket> InQueue(string queue, IMongoCollection<Ticket> tickets) =>
        tickets.AsQueryable().Where(t => t.Queue == queue).OrderBy(t => t.Id);
}
```

If row visibility varies by caller, include its predicate in the returned selection. The same renderer handles an EF Core `DbSet<Ticket>` query and an `IQueryable<Ticket>` returned by an Arc-wrapped controller. Arc calls `Count()` before applying requested ordering, `Skip` and `Take`. Don't apply those window operators yourself. Count and enumeration are separate reads. Keep predicates translatable; `ToList().AsQueryable()` pages in memory, not in the database. Use `boundedRows.AsQueryable().OrderBy(t => t.Id)` only for a deliberately bounded in-memory selection.

## Request, policy and response

On GET append `?queue=triage&page=1&pageSize=2&sortBy=id&sortDirection=asc` to the query route. The model-bound reader reserves those four controls case-insensitively. An integer size enables paging; absent or unparsable size means unpaged, absent or unparsable page means zero. Both sort controls must be present and nonempty. The reader converts the field to Pascal case and accepts `asc`/`ascending` and `desc`/`descending` case-insensitively; other directions fail parsing. An Arc-wrapped controller action and a multiplexed live subscription read the same four controls more leniently: only `desc` (any casing) sorts descending, and every other nonempty direction silently sorts ascending rather than failing, so send exactly `asc` or `desc`.

For structured QUERY send:

```json
{"arguments":{"queue":"triage"},"paging":{"page":1,"pageSize":2},"sorting":{"field":"id","direction":"asc"}}
```

Here only a positive size enables paging. Omitting sorting or its field means `Sorting.None`; omitting direction with a field selects ascending order.

In a repository, inject `IQueryContextManager` (`Cratis.Arc.Queries`) and read `manager.Current.Paging` and `manager.Current.Sorting`. `Paging.NotPaged` has zero page and size; test `IsPaged`, not `Page != 0`. `Skip` is the product of page and size clamped to the nonnegative `int` range. Reject unreasonable offsets before doing costly reads.

Requested ordering replaces the query's primary order, with no automatic tie-breaker. Allow only unique public fields for this renderer, or implement an order ending in a unique key yourself. An unknown property may fail at execution; a real but masked field may leak ranking. For a query requiring pages, implement a discovered `IQueryFilter`. Inside `Task<QueryResult> OnPerform(QueryContext context)`, after matching this query's fully qualified `context.Name` (return success for unrelated queries):

```csharp
var p = context.Paging;
var result = !p.IsPaged || p.Page.Value < 0 || p.Size.Value is < 1 or > 100
    ? QueryResult.WithValidationError(context.CorrelationId, "pageSize", "Request a bounded page.")
    : context.Sorting != Sorting.None && context.Sorting.Field.Value != nameof(Ticket.Id)
        ? QueryResult.WithValidationError(context.CorrelationId, "sortBy", "Sort by id only.")
        : QueryResult.Success(context.CorrelationId);
return Task.FromResult(result);
```

Return `QueryResult.Unauthorized(context.CorrelationId)` instead only when the field is gated by the caller's permissions rather than unsupported for everyone.

With three authorized matches and unchanged data, expect one item on page 1 and `paging: {"page":1,"size":2,"totalItems":3,"totalPages":2}`. Size is the requested limit; total pages rounds up (zero for zero size). Verify the two IDs on page 0 do not recur. A shrinking total usually means a window was counted. An empty second page can mean two layers skipped rows.

The response `paging` has exactly four fields: `page`, `size`, `totalItems` and `totalPages`. It has no `hasNext`, `hasPrevious` or `pageSize`: the request control is `pageSize`, the response field is `size`. For a successful paged result, derive navigation from the zero-based `page`: a next page exists when `page >= 0 && totalPages > 0 && page < totalPages - 1` (do not add one to `page`, since a very large echoed index overflows), a previous one when `page > 0 && page - 1 < totalPages`. The requested page index is echoed without clamping, so `page` can be at or above `totalPages`: with three matches and size two, page 2 is already out of range, and the page just before an out-of-range one may not exist either. Such a result has an empty window only when the source actually windows the data, as a queryable or a rendered source does; a plain list is passed through unchanged while `page` still echoes the request. An unpaged result reports `page` 0, `size` 0 and `totalPages` 0, so test `size > 0` before computing navigation. An ordinary unpaged, non-observable query reports `totalItems` 0; an unpaged observable collection can report its match count there, in a one-shot HTTP snapshot as well as in live emissions, so do not use `totalItems` to detect paging.

## When the repository already cut the page

Use a distinct source type and implement `IQueryRendererFor<TSource>` rather than returning the items alone. The first discovered renderer whose source type accepts the result wins; ensure its concrete class is resolvable from DI and avoid overlapping source types. For example, after the repository has counted authorized matches and applied the current order and window exactly once:

```csharp
public record TicketWindow(int MatchingCount, Ticket[] Rows);

public class TicketWindowRenderer : IQueryRendererFor<TicketWindow>
{
    public QueryRendererResult Execute(TicketWindow window, QueryContext context) =>
        new(window.MatchingCount, window.Rows);
}
```

## When the page must stay live

With Arc's MongoDB integration and observation configured, return `ISubject<IEnumerable<Ticket>>` (`System.Reactive.Subjects`) from the model method and use `tickets.Observe(t => t.Queue == queue)` (`MongoDB.Driver`). For a native BSON predicate use `tickets.Observe(Builders<Ticket>.Filter.Eq(t => t.Queue, queue))`; the collection overloads also accept find options. Leave `ignoreQueryContext` off: the integration applies sort and page and maintains the filtered total. Mongo orders by mapped fields, uses `_id` ascending to break ties and falls back to `_id` for a page without a usable sort field. Enforce the same public sort policy before observation.

With EF Core observation use `db.Tickets.Observe(t => t.Queue == queue)` (`Microsoft.EntityFrameworkCore`); register `services.AddEntityFrameworkCoreObservation()` and attach `options.AddObservation(serviceProvider)` when configuring the context. The optional `configure` function shapes the base query (e.g. includes); don't window it there. Select a subscription with the new controls when navigating. Test a write that moves a matching row across the boundary, including the new total when a row enters or leaves the selection.

## Not supported in this SDK

- Automatic windowing of a plain list or arbitrary collection subject: return a queryable for a finite page, or a context-aware collection observation for live data. `ObserveById` and `ObserveSingle` aren't collection pages.
- A plain pre-paged DTO as Arc paging metadata: return a rendered source as above. Use `[AspNetResult]` only for an independent MVC response contract, not to obtain Arc paging.
- Automatic application-specific size caps and field authorization: enforce them before rendering. Don't silently truncate unpaged reads.
- React paging and Suspense hooks in C#: use the generated frontend collection proxy in the client (`cratis-arc-generate-proxies`).

## Common mistakes

- Applying `Skip` and `Take` twice: return the filtered selection to the renderer.
- Counting all rows instead of the authorized, filtered selection.
