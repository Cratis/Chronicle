<!-- cratis-ai-managed: skills/cratis-performance-review/references/kotlin.md -->
# Kotlin performance checks

## Finite reads

With the Arc Spring Data integration, request `Pageable` (or `Sort` for sorting
without a window) in a model-bound query. Pass the pageable and filter to the
repository and return its `Page<T>`. Do not fetch a list and wrap a slice to
imitate provider paging. Count and order using the same selection that supplies
rows. Index both the filter and the ordering and ensure stable page boundaries.

For explicit adaptation of `QueryRequest`, `JpaQueryRequestAdapter.toPageable`
and `MongoQueryRequestAdapter.toPageable` produce a zero-based page; a zero size
produces `Pageable.unpaged` with the requested sort. Verify the omitted-page
path and cap large requests in the application. Not supported in this SDK:
returning a provider-backed queryable for Arc to translate — execute the
Spring Data query with `Pageable` and return the Spring Data page.

## Live queries

Spring Data observable services re-read snapshots on changes; budget the query
per refresh and use a filtered query or `observeById` where appropriate. A cold
`Flow` owns its initial read and observation per collection of the flow;
`observeShared` shares an observation and replays the last snapshot while there
are subscribers. Cancel when done. Diff transfer does not make reads incremental.

## Observer delivery

Chronicle reactor and reducer registrations enable pages, but do not expose
per-observer page event, byte or delay bounds. Not supported in this SDK:
client-declared page size bounds — review the kernel page limits instead.
Tune reducer partition parallelism with `Reducer.maxConcurrency`.

## Projection variants

Use fluent `variantOf` with a shared identity class and the read-model key
property, and `entersOn` with the entering event class. Omit `autoMap()` where
already active; preserve `noAutoMap()` where matching fields must not copy.
