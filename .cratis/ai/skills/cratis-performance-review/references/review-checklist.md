<!-- cratis-ai-managed: skills/cratis-performance-review/references/review-checklist.md -->
# Performance review checklist

## Contents

- Events and observers
- Projections, reducers and replay
- Read models and their store
- Queries and live queries
- Commands
- Backend code
- Frontend
- Writing findings

Work through the sections the diff touches. Each item names what to look for and
the cost it causes; the mechanisms are described in the capability catalog.

## Events and observers

- **Events are small.** No embedded file, encoded binary or unbounded list in an
  event; store the content elsewhere and carry a reference.
- **Handlers do not re-read history.** A reactor or reducer handler does not read
  the event log or a passive read model per event; that repeats a fold for every
  event of every replay. Handlers are matched by the event type they observe, not
  by name, so find them by that type.
- **Remote calls are batched where supported.** Use a page batch handler to
  combine downstream writes instead of sending one request per event. Side
  effects whose order matters stay in one handler; separate handlers have no
  relative ordering guarantee.
- **Handlers receive only what they act on.** A reactor that discards most of
  its events by tag, event source type or event stream type declares that as a
  reactor filter instead.
- **Delivery fits the client.** Confirm that the client accepts pages and can
  configure page bounds; otherwise review the kernel's limits for its actual
  delivery path. Budget event JSON plus reducer state, including cold states
  missing from the estimate, and leave room for metadata and wire overhead.
  Check a large single event, which can be sent alone even above the page bound.
- **Tuning matches the bottleneck.** Distinguish registration, subscription,
  wake, catch-up admission and step concurrency from a delivery deadline. If
  recovery is waiting after a timeout, check the original subscriber's fence
  before proposing more workers.
- **Reducer concurrency is safe.** If reducer code holds mutable state across
  calls, configure one concurrent fold where possible or keep state per partition.
- **History is skipped deliberately.** A new reactor that must not act on old
  events starts at the tail; a side effect that must not repeat on replay is
  once-only or has a replay handler. Renaming a reactor makes it a new one.
- **History reads are bounded.** No unpaged read of a long event history, and no
  forward read from near the tail trimmed in memory; where paged event reads
  exist, page by sequence number or read newest first.
- **Related facts are appended together.** Several events from one decision go
  in one atomic append-many, not a loop of single appends.

## Projections, reducers and replay

- **Size every definition change.** Only adding types with no history needs
  no backfill. For a reducer addition with history, check that every type keys
  by event source and that added events follow all previously consumed events
  for each affected source. Budget the scan to classify it as well as the
  partial replay. Other changes needing a rebuild use full replay; check policy
  and estimate against production history, not seed data.
- **Visibility depends on the sink.** Indexed container sinks retain the old
  primary for key reads until shadow promotion. An event-sequence sink can show
  facts published during replay. When sizing retained history, a redacted slot
  still exists but holds a marker, not its original payload.
- **Joins multiply work.** A joined event updates every read model whose join
  property matches its key; a mapped event looks up the latest stored event of
  each joined type.
- **Fluent mapping uses conventions where safe.** Flag redundant AutoMap calls
  or same-name setters only when the convention is already active and removal
  preserves the definition's behavior, including any same-name collisions.
- **Variants follow divergent lifecycles.** Consider separate stage-specific
  projections when callers query each stage independently or shapes diverge.
  Check that entering events move the same entity key and that update-only
  events do not create variants. Keep a single indexed model for a shared shape
  and predominantly cross-stage reads.
- **Passive models are inventory, not a smell.** Assess history length and read
  frequency against consistency needs. A per-key passive read folds the relevant
  history from the start; repeated reads are not incremental cache hits. Prefer a
  materialized model for frequent reads over long histories when freshness
  permits.
- **Passive is correct for the shape.** A projection that joins other event
  sources or derives its key from event content stays materialized.
- **Direct store queries see only stored state.** A passive model has no stored
  instances; never materialize a secret just to make a store query work.
- **Conversions keep their guards.** When proposing a reducer-to-projection
  conversion, preserve admission and ordering guards; an unconditional setter
  can resurrect or prematurely create state.

## Read models and their store

- **Indexed filters.** Queries filter and sort on declared indexes, with
  composite order matching filter then sort. A hand-made index on the primary
  does not carry over to a promoted shadow container.
- **Bounded lists.** A growable list uses server-side paging and does not
  materialize before slicing.
- **No N+1.** One query returns what the caller needs.
- **A count is a count.** Loading a collection to measure its length is an
  unpaged list in disguise.
- **Slim summaries.** Prefer projection-backed summaries over repeatedly
  assembling broad collections. Composing several sources in one query is
  supported; bound each input and estimate recomputation.
- **Bounded embedding.** Embed bounded related state, not growing histories;
  page timelines separately.
- **Small-population reads stay small.** Whole-collection reads and collection
  observations suit small populations; filtering afterwards does not reduce the
  work. Event-count-capped reads and snapshots belong to diagnostics.
- **Waiting is occasional.** Waiting for observer completion serves an occasional
  read-after-write, not every append, and its result is checked for failed
  partitions or timeout.
- **Windows stay on their grid.** A materialized window read keeps one window
  size and steps the offset by it.

## Queries and live queries

- **Paging reaches the database.** Check the provider's finite paging path in
  your language reference. Filter before counting and slicing, and do not
  slice twice. Verify the page result and its total against the same filter.
- **Paging is not proof of a cap.** Check omitted and excessive page sizes;
  enforce a separate bound where the provider does not. Test repeated primary
  sort values at adjacent page boundaries.
- **Live queries pay for the initial read and subsequent writes.** Trace
  whether the producer retains matches, looks up membership, re-reads pages or
  re-counts on writes outside the page. Estimate reads after reconnect and cap
  supporting sources in composed queries. See Live queries in your language
  reference for the provider in use.
- **Producer work has an owner.** Check whether creation or subscription starts
  work and who releases callbacks, cursors and subjects on teardown.

## Commands

- **Payloads carry only used fields.** Every response field is serialized,
  sent and parsed on every call.
- **Validation stays cheap.** Validation runs on every attempt, including
  rejected ones; flag an I/O lookup there that an event constraint or a single
  indexed read could replace.

## Backend code

- Apply provider-translatable filters before materializing a result.
- Avoid repeated expensive or side-effectful enumeration; materialize once when
  a bounded result is reused.
- Serialize large objects into logs only at debug level.
- Do not move naturally asynchronous work onto a thread-pool hop.

## Frontend

- **Server-paged tables.** A growable query-backed table uses
  `DataTableForQuery`, `DataTableForObservableQuery`, `DataPage` or the proxy
  paging hook; loading a page does not fetch every row.
- **Page-scoped sorting.** Table sort, filter and search cover only the loaded
  page unless `serverQuery` is set; flag it when users expect the whole result.
  With `serverQuery`, verify that `toArguments` supplies filters and search the
  query actually applies, `sortFields` maps mismatched column names, and the
  search delay avoids a request on every keystroke unless intended. The table
  resets to the first page when those controls change.
- **PivotViewer does not page.** Check initial fetch and worker copy size, local
  accessor and filter-count cost, search, layout and drawing separately. Try
  the no-worker fallback on target devices; keep data and accessors stable,
  send only the useful subset, and load heavy detail when opened.
- **Live transport.** Direct mode opens one connection per live query and can
  exhaust the browser's per-origin limit; prefer hub mode. Full transfer mode
  resends whole collections on every change; keep delta transfer unless a
  consumer needs full results.
- **Render stability.** Check object and array props when a memoized or
  expensive child re-renders, effect dependencies that are missing or
  over-broad, and large collections rendered without stable references.
- **No deep clone by serialization round trip.**
- **Cache expectations.** Within the cache retention window a returning
  observable view reuses its subscription; an ordinary query fetches again.

## Writing findings

**Say what the finding costs and at what scale.** "This is slow" is not
actionable; "this scans the whole collection on every page load, so it is fine
at hundreds of rows and not at tens of thousands" is. Distinguish measured cost
from code-shape inference; use the shared scope line to name unmeasured behavior.
