<!-- cratis-ai-managed: skills/cratis-performance-review/references/typescript.md -->
# TypeScript performance checks

## Finite reads

- For a growing list, use `queryOptions()` with `MongoCollection.queryPage` or
  `DrizzleReadModels.queryPage`. Both count, sort and window in the store using
  the query options. MongoDB uses `_id` and Drizzle uses the primary key as a
  tie-breaker. Sort on declared fields backed by store columns or fields.
- Both providers cap reads with `maxPageSize` (at most 10,000). A request above
  the cap, or an unpaged result too large to fit, is rejected rather than
  silently shortened. Count and page are separate reads. Index both paths.
- Not supported in this SDK: returning a provider-backed queryable for Arc to
  translate — take `QueryOptions`, do the filtered count and window in the
  provider, and return `queryPage(items, totalItems)` from a custom handler.
  Ordinary arrays are sorted and sliced in memory, suitable only for small
  inputs; some APIs such as MongoDB collection `find` can fetch unbounded data.

## Live queries

`MongoCollection.observe` (or `observeIterable`) opens a change stream per
subscription at first read. It reads a full initial result and re-runs the
selection on collection changes, including changes outside the filter; queued
changes coalesce. Use `observeById` or `observeByIdIterable` for a single key.
Cancellation or iterator exit closes the cursor. Use a deployment that supports
change streams. Sorting and paging an observed list happens in memory on each
emission, after reading all matches. Not supported in this SDK: provider-backed
paging of `MongoCollection.observe` — keep the live selection narrow or use
`queryPage` when a large result need not be live.

## Observer delivery

Use `batchSize` options `maxEvents`, `maxBytes`, `maxDelayMilliseconds` (not
applied by the kernel) and reducer `maxConcurrency`. Budget state and encoding
headroom and do not assume the requested page count will be filled.

## Projection variants

Use fluent `variantOf` and `entersOn` for distinct stage projections keyed by
one logical entity. Check that entry is the create path and shared updates
cannot create an inactive stage. Omit an explicit `autoMap()` where the scope
already enables it; preserve `noAutoMap()` when matching fields must not copy.
