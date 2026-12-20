<!-- cratis-ai-managed: skills/cratis-performance-review/references/csharp.md -->
# C# performance checks

## Finite reads

- **Native MongoDB snapshot:** use `Find` with an expression or a typed
  `FilterDefinition<T>` for a one-shot lookup or deliberately bounded query.
  Filter in MongoDB; materializing a list does not let Arc page it later.
- **Finite Arc page:** return a provider-backed `IQueryable<T>` from the
  model-bound query, with filters but without an application `Skip` or `Take`
  for the requested page. MongoDB's `AsQueryable()` on the collection is valid
  for this path; on a loaded list it does not push work to MongoDB. Check that
  the specific expressions translate. Arc counts, applies client sorting and
  appends the page window before execution by the provider.
- **Ordering and bounds:** requested `sortBy` replaces the primary ordering;
  use a unique order or control permitted sorts to keep page boundaries
  stable. A `pageSize` is not an application cap, and supplying none can read
  every match. A materialized list or array does not get built-in slicing.
- **Chronicle windows:** align skip to a multiple of take. Off-grid offsets
  fetch a covering window from the start and slice locally.

## Live queries

- **MongoDB:** use `Observe` for a collection, `ObserveSingle` for one match,
  or `ObserveById` for a known key. Supply an expression or native
  `FilterDefinition<T>` to filter snapshots at the provider, not by filtering
  emitted lists. Change streams are shared within the
  database/client boundary; they require a supporting replica set or sharded
  deployment. Filtered unpaged observations hold the matching set and look up
  membership on inserts, updates and replacements. Unfiltered observations
  skip the membership lookup. Reconnects with possible missed changes re-read
  results. Paged observations re-read and recount on collection change batches.
- **Composition:** pass `ignoreQueryContext: true` to supporting `Observe`
  sources to avoid paging, sorting and replacing the primary total. Single
  MongoDB documents already ignore these controls. If composition changes
  result cardinality, compute its total rather than reusing the primary count.
- **MongoDB cleanup:** dispose directly owned subscriptions. Do not create an
  observation that is never subscribed; its setup is not deferred until
  subscription.
- **Entity Framework Core:** `Observe` re-runs the query and its filtered count
  in a fresh scope on detected changes. Use `ignoreQueryContext: true` on
  auxiliary sources. SQLite does not observe external writes. Own the producer
  lifetime and complete its subject when finished: disconnect only disposes the
  client's subscription, and completing on one disconnect can cut off others.

## Observer delivery and mapping

- `BatchSize` sets `MaxEvents`, `MaxBytes`, `MaxDelayMilliseconds` (not enforced
  by the kernel), and reducer `MaxConcurrency`. Allow for reducer state and
  wire overhead before choosing `MaxBytes`; use concurrency one only when
  a fold cannot safely overlap another partition.
- Fluent `AutoMap()` is on at the projection root; remove a redundant enabling
  call or same-name setter only after checking behavior. Use `NoAutoMap()`
  when matching names must not copy; explicitly re-enable auto-mapping in a
  child scope if its parent opts out.

## Projection variants

- `[VariantOf<TIdentity>]` groups model-bound read models; use
  `VariantOf<TIdentity>(keyAccessor)` on fluent projections. Declare the same
  logical entity key in every variant.
- `[EntersOn<TEvent>]` or `EntersOn<TEvent>()` selects each variant's entry
  events. The group supplies peer removals. These asynchronous updates do not
  make transitions atomic or enforce allowed business transitions.
- `[GlobalFor<TIdentity>]` shares model-bound update mappings across a group;
  every variant needs the mapped member. In fluent projections declare the
  shared mappings in each builder. A non-entering event cannot create a
  variant, but its stored value can populate one on entry.
