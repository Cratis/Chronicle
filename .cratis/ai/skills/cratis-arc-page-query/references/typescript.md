<!-- cratis-ai-managed: skills/cratis-arc-page-query/references/typescript.md -->
# Page a collection in a Node query

## Default: count and window in storage

Inject `queryOptions()` alongside the scoped store. `QueryOptions` carries optional `paging` and `sorting`, not business arguments. Names are illustrative. Given a model `Ticket` with declared scalar fields and a declared key, an existing Mongo client, tenant database resolver and Arc host:

```typescript
import { query, queryOptions, readModel, service, type QueryOptions } from '@cratis/arc.core';
import { mongoCollection, type MongoCollection } from '@cratis/arc.mongodb';

@readModel()
class TicketQueries {
    @query(service(mongoCollection(Ticket)), queryOptions())
    static open(tickets: MongoCollection<Ticket>, options: QueryOptions) {
        return tickets.queryPage({ status: 'open' }, options);
    }
}

builder.add(TicketQueries).withMongoDB({ client, databaseNameResolver, readModels: [Ticket], maxPageSize: 50 });
```

Use a trusted filter covering the caller's permitted selection. The collection counts that filter and fetches the ordered window separately; do not assume snapshot isolation. Caller sorting resolves through the model codec. The optional third argument supplies find options, e.g. `{ sort: { priority: -1 } }`: requested field first, remaining provider order next, `_id` for stability. Do not supply skip or limit. `maxPageSize` defaults to 100 (1–10000); requests above the cap fail, as do unpaged requests with more matches than the cap.

For raw documents instead, configure `new MongoReadModels({ client, databaseForTenant, filterFor, sortableFields: ['priority'], maxPageSize: 50 }, 'tickets')`. Call `models.queryPage(context, input, options, { sort: { priority: -1 } })` in the query. Without `sortableFields` no caller sort is allowed. The raw adapter defaults to 100 and accepts a positive safe-integer maximum. Use `models.page(context, input, request, findOptions)` for a storage read with explicit `PageRequest`, not as the Arc page wrapper. When reading protected raw Chronicle documents, configure `readModel` and register it with `withChronicle` for compliance release; don't project away required fields.

## SQL and live windows

For a Drizzle store use `@cratis/arc.drizzle`, mapping the model to its table with a primary key. For example:

```typescript
builder.add(TicketQueries).withDrizzle({ dialect: DrizzleDialect.SQLite, database,
    readModels: [{ type: Ticket, table: ticketsTable }], maxPageSize: 50,
    observation: DrizzleObservation.InProcess });
```

Inside the query class:

```typescript
@query(service(drizzleReadModel(Ticket)), queryOptions())
static open(rows: DrizzleReadModels<Ticket>, options: QueryOptions) {
    return rows.queryPage(eq(ticketsTable.status, 'open'), options);
}

@query({ observable: true }, service(drizzleReadModel(Ticket)))
static liveOpen(rows: DrizzleReadModels<Ticket>) {
    return rows.observe(eq(ticketsTable.status, 'open'));
}
```

Use Drizzle's `eq`; pass `undefined` for no filter. Drizzle sorts by a declared sortable field then remaining primary-key columns ascending, or by primary key alone. Its maximum defaults to 100 (1–10000) with the same rejection policy as the model-bound Mongo collection. Omit `observation` for ordinary reads.

A model-bound live query returns the **complete bounded selection**, never a page: `rows.observe(filter)` for Drizzle, `tickets.observe({ status: 'open' })` on a `MongoCollection` (change streams need a replica set or sharded cluster). Each emission is a full snapshot. Arc sorts and windows every snapshot in memory with the subscription's controls and reports that snapshot's length as `totalItems`; storage still reads all matches on every change, so keep the filter narrow. The bound is `maxPageSize` for Drizzle and `maxObservableItems` for MongoDB (1000 unless set, at most 10000, in the `withMongoDB` options). A selection above the bound fails the subscription instead of delivering a partial list. Returning a page from a model-bound observable query is rejected when the application is built.

Live SQL observation requires configured change notifications: in-process announcements for local changes, or a configured PostgreSQL listener and application-owned triggers. A storage-windowed live page exists only as `rows.observePage(filter, options)`, returned from the `observe` callback of a low-level `defineObservableQuery` definition listed in the host's `observableQueries` option. On notification it re-reads count and window in SQL and retries inconsistent lengths, not indefinitely. Generated client proxies cannot consume that shape, so prefer the bounded form unless the selection cannot be narrowed.

## Request and response

GET `?page=1&pageSize=2&sortBy=priority&sortDirection=desc` asks for the second window. QUERY sends `{ "arguments": {}, "paging": { "page": 1, "pageSize": 2 }, "sorting": { "field": "priority", "direction": "desc" } }`. Do not put controls inside `arguments`. On GET an absent or unparsable size leaves paging off; a parsed nonpositive size fails. Page defaults to zero. Structured paging activates only for positive size. Active paging rejects negative page. Field names start with an ASCII letter followed by letters, digits or underscores; direction defaults to ascending and accepts `asc`/`ascending` or `desc`/`descending`, case-insensitively. A valid name is not authorization to sort by it.

With three open tickets expect `data` of length one and `paging: { page: 1, size: 2, totalItems: 3, totalPages: 2 }`. Without paging the metadata fields are all zero, even for a nonempty result.

## Other result shapes

- **Bounded collection:** return the whole authorized array, e.g. `return cachedTickets.filter(ticket => ticket.status === 'open')`. Arc sorts by a scalar own property, counts, then slices. Keep equal-field input order deterministic. For live bounded data emit whole arrays from an observable query; each snapshot is sorted and windowed with that subscription's controls.
- **Repository-cut page:** `return queryPage(items, filteredCount, appliedSort)` from `@cratis/arc.core`. Supply the actual applied sort, matching both requested field and direction. Arc doesn't slice again: the length must match the requested window, including zero beyond the end, or equal the full count when unpaged. A mismatch is a validation failure. Enforce a narrower field policy with `throw new InvalidQuerySort()`; for excessive size use `throw new QueryPagingRequired(cap)`, or `(cap, true)` for an excessive unpaged count.
- **New provider type:** implement the scoped `QueryRenderer` contract, mark the class `@queryRenderer()` and register it with `builder.add(TicketRenderer)`. For an application-defined selection that already knows how to count and window:

```typescript
@queryRenderer()
class TicketRenderer implements QueryRenderer {
    canRender(value: unknown) { return value instanceof TicketSelection; }
    async render(value: unknown, context: ExecutionContext, options: QueryOptions) {
        if (!(value instanceof TicketSelection)) throw new TypeError();
        const { items, total, appliedSort } = await value.readWindow(context, options);
        return queryPage(items, total, appliedSort);
    }
}
```

- **Generated React collection proxies:** in a component, `const [result, perform, setSorting, setPage, setPageSize] = OpenTickets.useWithPaging(20)` starts an argument-free ordinary query at page zero. Import `{ Sorting, SortDirection }` from `@cratis/arc/queries`. Pass one object: `await setSorting(new Sorting("priority", SortDirection.descending))`; `await setSorting(Sorting.none)` clears the requested sort. Use `setPage(1)` for the second window. An observable collection omits `perform` from the tuple. Use `useSuspenseWithPaging` instead in a Suspense view. These are client hooks, not server operations; see `cratis-arc-generate-proxies`.

## Not supported in this SDK

- A storage-windowed live page from a model-bound query, for either store, and any storage-windowed live MongoDB page: observe the bounded selection, narrowed by query arguments, and let Arc window each snapshot.
- Paging or sorting a scalar/single-result observation: query it without collection controls, or expose a collection.
- Automatic deferred LINQ/provider translation: call a store's page operation or register a renderer; don't return a cursor expecting Arc to count it.
- Client-defined compound sort expressions: accept one public field and establish deterministic secondary ordering in the provider.
