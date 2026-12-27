<!-- cratis-ai-managed: skills/cratis-arc-page-query/references/kotlin.md -->
# Page an Arc Kotlin collection query

## Let Spring Data return the window

Start with a working generated Arc Spring Boot query (`cratis-arc-expose-query`), a mapped read model, and its configured Spring Data repository. Use `io.cratis:arc-spring-data-jpa` or `io.cratis:arc-spring-data-mongodb` for the corresponding integration. Names below are illustrative. This member of a `@ReadModel` companion object assumes the repository already limits both rows and count to the caller's authorized scope.

```kotlin
@JvmStatic
fun byDepot(
    depot: String,
    pageable: Pageable,
    @FromServices tickets: TicketRepository
): Page<Ticket> {
    require(pageable.isPaged && pageable.pageSize in 1..100)
    require(pageable.sort.all { it.property == "id" })
    val order = if (pageable.sort.isSorted) pageable.sort else Sort.by("id")
    return tickets.findByDepot(depot, PageRequest.of(pageable.pageNumber, pageable.pageSize, order))
}
```

`Page`, `Pageable`, `PageRequest` and `Sort` are from `org.springframework.data.domain`; `FromServices` is from `io.cratis.arc.artifacts`. Declare exact non-null `Pageable` for paging and sorting, or `sort: Sort` for sorting alone. These are generated infrastructure inputs, not client arguments; if both are declared, `sort == pageable.sort`. With either input, declare exact `Page<T>` as the return type. The generated performer converts the database page to an Arc page before rendering. Don't return `page.content` and lose `totalElements`.

GET example: `?depot=east&page=1&pageSize=2&sortBy=id&sortDirection=desc`. The equivalent QUERY body is `{"arguments":{"depot":"east"},"paging":{"page":1,"pageSize":2},"sorting":{"field":"id","direction":"desc"}}`. Reserve the four GET control names. Given three authorized east tickets, page 1 contains only the lowest ID; `paging` is `{"page":1,"size":2,"totalItems":3,"totalPages":2}`. The count and fetch do not guarantee a snapshot across writes.

## Forward controls or supply an authoritative page

In code receiving a `QueryContext`, use `context.request.paging` and `context.request.sorting` (`io.cratis.arc.queries`). `QueryPaging(page, pageSize)` rejects negative values; both omitted wire numbers default to zero. `QueryPaging.UNPAGED` disables the window. `QuerySorting(field, direction)` takes `QuerySortDirection.ASCENDING` or `DESCENDING`; `QuerySorting.UNSORTED` has an empty field. An omitted direction means ascending; `asc`/`ascending` and `desc`/`descending` are case-insensitive. A blank field yields no Spring sort.

When adapting an existing repository manually, validate the field and bounds **before** translation. For instance, in a scoped JPA adapter taking `context`, `depot` and `tickets`:

```kotlin
val request = context.request
require(request.sorting.field == "id") // this adapter requires an explicit unique order
require(request.paging.pageSize in 1..100)
val pageable = JpaQueryRequestAdapter.toPageable(request)
return JpaQueryPageAdapter.toQueryPage(tickets.findByDepot(depot, pageable))
```

Use `JpaQueryRequestAdapter.toSort(request)` for sort alone. For Mongo substitute `MongoQueryRequestAdapter.toPageable` / `toSort` and `MongoQueryPageAdapter.toQueryPage`. Packages are `io.cratis.arc.springdata.jpa` and `io.cratis.arc.springdata.mongodb`. Size zero translates to `Pageable.unpaged(sort)`, **not** a default cap. Both page adapters preserve content order and the provider total; an unpaged Spring page reports Arc page and size zero.

Without Spring Data, a performer can supply `QueryPage(rows, paging.page, paging.pageSize, matchingCount)` where `rows` are already ordered and windowed and `matchingCount: Long` counts the full filtered selection. Arc copies the list; the default pipeline preserves this window even when it is empty. The result's `PagingInfo.totalPages` rounds up, is zero for size zero and saturates at `Int.MAX_VALUE`.

## Bounded collections and live pages

For a small bounded selection, return the **whole** authorized `List<Ticket>`, for example `return visibleTickets.filter { it.depot == depot }.sortedBy { it.id }`. With no matching application renderer, Arc materializes an `Iterable`, counts it, sorts by the requested public comparable property, then takes the window. An unknown/inaccessible property on a participating type fails; serialization annotations are not a sort allow-list. Validate permitted keys separately. A page past the end has no rows but retains the count.

For a bounded live collection in a single-store Mongo application, `queries.observe(Ticket::class.java, filter)` on an injected `MongoObservableQuery` returns a `Flow<List<Ticket>>`; supply an authorized Spring Data Mongo `Query` without a limit or offset. Change streams require a replica set or sharded cluster. Pass the captured tenant and configure tenant routing in tenant-scoped applications. Each replacement snapshot goes through rendering with the subscription controls. For large selections, have the observation's provider recompute both count and window on changes and emit `QueryPage` values rather than presenting a cut list as the entire snapshot. Resubscribe with new controls when navigating.

## Custom source types

Register a `QueryRendererFor<T>` Spring bean only if a provider cannot directly yield a page. For example, for a source whose `readPage` enforces the policy and returns a `QueryPage<Ticket>`:

```kotlin
@Bean
fun ticketRenderer(): QueryRendererFor<TicketSelection> = object : BlockingQueryRendererFor<TicketSelection> {
    override fun queryType() = TicketSelection::class.java
    override fun renderBlocking(query: TicketSelection, current: QueryRendererResult,
                                context: QueryContext): QueryRendererResult {
        val p = query.readPage(context)
        return QueryRendererResult(p.items, PagingInfo(p.page, p.pageSize, p.totalItems))
    }
}
```

`PagingInfo` is in `io.cratis.arc.results`. For asynchronous work implement `QueryRendererFor<T>.render(query, current, context): CompletionStage<QueryRendererResult>`. Matching uses the **original** value's runtime type; each stage receives its predecessor's data and paging in `current`. `order()` defaults to zero, lower first, registration order breaks ties. A matching chain owns the result: no automatic iterable processing afterward. Register `QueryableQueryRenderer()` explicitly in a matching iterable chain only to process its current unwindowed projection. Use `InterceptReadModel<T>` to transform delivered models, not to infer totals.

## Not supported in this SDK

- Automatic iterable fallback for an original JVM array: return a bounded `List` instead. An arbitrary page-shaped DTO is not a `QueryPage`; adapt it explicitly.
- A built-in per-query maximum, field allow-list, or secondary sort in the wire controls: enforce bounds and permitted keys in application policy and append a unique key in storage when sorting on nonunique values.
- Kotlin React paging hooks: generated collection-client controls belong to the TypeScript client; use `cratis-arc-generate-proxies` there, not a Kotlin handler parameter for each control.
