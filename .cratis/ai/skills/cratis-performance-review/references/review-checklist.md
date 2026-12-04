<!-- cratis-ai-managed: skills/cratis-performance-review/references/review-checklist.md -->
# Performance review checklist

## Step 1 — Chronicle and event sourcing

- **A projection joins on events, never on a read model.** A read-model join
  forces a re-read the projection engine cannot optimize, and it makes the
  projection depend on another observer's position.
- **A reactor does not re-query the event log inside its handler.** The event it
  received already carries what it needs. (Reactor dispatch is by the handler's
  first parameter type — the method name is free, so look for the event-typed
  parameter, not for a method called `On`.)
- **A new projection can replay all earlier events without failing.** Ask it
  explicitly: at production volume, does this projection complete a full replay?
- **Events are small.** No large blob and no base64 payload embedded in an
  event; put the content elsewhere and carry a reference.
- No eager load of a whole event sequence without paging or filtering.
- AutoMap is on by default. Hand-mapping every property is both a maintenance
  and a cost problem — and, since AutoMap runs anyway, it does not save the work
  it appears to.

## Step 2 — Read models and their store

- Queries filter on indexed fields. An unintentional full-collection scan is the
  most common finding here.
- Flag a growable list that does not use server-side paging or materializes
  before slicing.
- No N+1: one query returns what the caller needs.
- A count is a count. Hydrating the collection to measure its length is the
  same finding as an unpaged list, wearing different clothes.
- Prefer slim projection-backed summaries over repeatedly assembling broad
  collections. Query composition is supported; one collection per query is not
  a framework requirement. Bound each input and measure recomputation.
- Embed bounded related state, not growing histories; page timelines separately.
  Evaluate variants for divergent lifecycle shapes, not every status field.
- Preserve reducer admission and ordering guards when proposing a projection
  conversion; an unconditional setter may resurrect or prematurely create state.
- Count passive models as inventory, not a smell. Assess history length and read
  frequency against consistency and security needs. A per-key passive read folds
  relevant history from the start; repeated reads are not incremental cache hits. Prefer a
  materialized projection for frequent long-history reads when freshness permits. `IMongoCollection<T>` cannot
  read passive computed state; never materialize secrets to make that query work.
- For MongoDB `Observe`, distinguish incremental changes to an unpaged set
  from a paged observation. Review unpaged membership lookups and reads on
  resynchronization. For a paged set, Arc rereads the sorted page for each
  batch of held changes and recounts the filtered set unless query context
  is ignored. These reads happen even when neither result changes enough to
  emit. Review indexes and cost for both
  the page query and the filtered count at the expected update rate. For
  live query setup, see `cratis-arc-expose-query` in `cratis/application`.

## Step 3 — Commands and queries

- A response payload carries only fields the client uses.
- Command validators are synchronous and in-memory. Validation is on the hot
  path of every attempt, including the ones that will be rejected — an I/O call
  there is paid on every request.
- No `await Task.Run(() => syncWork)` wrapping for work that is naturally
  asynchronous.

## Step 4 — .NET

- For provider-backed reads, apply translatable filters before materializing.
- Avoid repeated expensive or side-effectful enumeration. Materialize once
  when the bounded result must be reused.
- Large-object logging uses the destructuring form only at `Debug` level, so a
  production log level does not pay to serialize it.

## Step 5 — React

- A growable query-backed table uses server paging, for example
  `DataTableForQuery` with a provider-backed Arc query. Verify that loading a
  page does not fetch every row.
- Check object and array props when a memoized or expensive child re-renders.
  Stabilize a reference when its identity actually causes avoidable work.
- `useEffect` dependencies are correct — neither missing nor over-broad. An
  over-broad dependency list can re-run the effect when an unrelated
  dependency changes.
- Components over large collections hold stable references or are memoized.
- No `JSON.parse(JSON.stringify(x))` deep cloning.
