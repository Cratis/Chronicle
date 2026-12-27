---
name: cratis-performance-review
description: Use when reviewing a Cratis application change for read-model read cost, replay cost, observer throughput, event or payload size, paging and live-query cost, or frontend table scalability. Not for a general correctness review (use cratis-code-review), a security or data-exposure audit (use cratis-security-review), adding paging (use cratis-arc-page-query) or diagnosing a live lagging observer (use cratis-chronicle-inspect-observer).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-performance-review/SKILL.md -->

# Cratis performance review

## Contents

- When to use
- How cost arises in a Cratis application
- Default review path
- Capability catalog
- Report
- What breaks
- How it is proven

## When to use

Use this skill to review a diff that touches Chronicle event types, projections,
reducers, reactors or read models; Arc queries, live queries or commands; or
Components tables and other frontend lists over growing data.

Route general correctness to `cratis-code-review`, new paging to
`cratis-arc-page-query`, and data exposure to `cratis-security-review`. Do not
duplicate findings; say whether over-fetching is a cost or exposure finding.
For runtime diagnosis use `cratis-chronicle-inspect-observer` or
`cratis-arc-diagnose-live-query`; for instrumentation use `cratis-observability`.

## How cost arises in a Cratis application

### Read paths

A read model is **materialized** by default: an observer writes each instance to
a sink (MongoDB, SQL or in-memory storage) as events arrive. A key lookup is a
stored lookup with no history replay, and it is eventually consistent: an append
returns before observers have processed it.

A **passive** read model has no stored instances. Every key lookup folds the
relevant history of that one event source from the start, so read cost grows
with history length and repeated reads are not incremental. A passive read sees
only the requested event source, so a projection that joins other sources or
derives its key from event content is wrong when passive. A direct store query
cannot see passive state at all.

When one caller must read its own append from a materialized model, it waits for
observer completion; that adds projection latency to that caller only. A
whole-collection read returns every instance, and filtering afterwards does not
reduce the work done.

### Where observers run

Projections run in the kernel; reducers and reactors run in the client. On live,
catch-up, replay and recovery paths, page-capable clients can receive multiple
partitions in one gRPC page; other clients receive one partition per delivery.
Events within a partition stay ordered. Repeated downstream calls or history
reads per event multiply the cost of replay.

### Replay and definition changes

If a definition change only adds event types with no history, there is nothing
to backfill. Partial replay applies only when a reducer change adds event types,
all events key by event source, and every added event follows the previously
consumed events in each affected source. It applies only those added events in
those sources, but classification can itself scan history. Projection changes
needing historical backfill, interleaved reducer additions, and changes to
mappings, keys, joins, filters, children or reducer fingerprints need full
replay. Operator policy determines execution versus recommendation.

For MongoDB, SQL and in-memory sinks, replay key reads see the old primary until
the rebuilt shadow is promoted. Declared indexes are recreated on the shadow;
manual indexes on the primary do not carry over. Event-sequence sinks have no
shadow swap: reads can see durable publications made during replay. Renaming a
reactor makes it new; by default it catches up from the start.

### Event retention and delivery cost

Budget for retained payloads in storage, replay and delivery. Store blobs
elsewhere and record a reference. Redaction keeps the sequence slot and audit
metadata but replaces the payload with a marker; later reads and replays do not
see the original content.

### Arc queries, live queries and the frontend

For growing lists, prefer filtering, counting and paging in the store. Check
whether paging runs in the provider, what happens without it, and what limit the
provider enforces. For live queries also budget the initial read, refreshes,
retained state and reconnects; those costs vary by producer and SDK.

## Default review path

Names in examples are illustrative.

1. **Inventory the changed surfaces.** List each changed event type, projection,
   reducer, reactor, read model, query, command and frontend list or table.
2. **Name every read path and its cost driver.** For each read, state whether it
   is a stored lookup, a passive fold (history length per key), a collection read
   (instance count), a materialized window, or a paged query (page read plus
   filtered count). State the scale at which it bites: "folds a shipment's full
   history on every request; fine at tens of events, not at tens of thousands".
3. **Size the replay.** Classify each definition change as no action, partial
   replay or full replay. Estimate classification and execution on production
   history, and check that rebuilt containers get the required indexes.
4. **Check the observers.** Look for per-event remote calls that a batch handler
   could combine, reads of the event log or passive models inside handlers, page
   sizes that exceed the receive limit after including reducer state and wire
   overhead, and reactors that should start at the tail or skip on replay.
5. **Check the events.** Flag embedded blobs, encoded files and unbounded
   collections in event payloads.
6. **Follow the caller path to the client.** Trace data from the store through
   the query to the rendered list. Read [the review checklist](references/review-checklist.md)
   and stop each finding where the evidence stops.
7. **Classify and report** using the Report section.

## Capability catalog

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Python applications use Arc for Python and the Chronicle Python client (`cratis-arc-select-backend-sdk`); this skill has no Python reference, so apply its steps to those APIs and name any gap.

For implementation see `cratis-chronicle-project-view`, `cratis-chronicle-reduce-state`,
`cratis-chronicle-react-to-fact`, `cratis-chronicle-record-event`,
`cratis-arc-expose-query`, `cratis-arc-page-query` and `cratis-components-display-list`.

### Chronicle read paths

- **Key lookup, materialized** — stored lookup without replay; default for
  frequent reads, lists, long histories and joins.
- **Key lookup, passive** — folds one event source's history on each read; only
  for short per-key histories read rarely, or read-after-write without waiting.
- **Stream-scoped read** — a passive model scoped to one event stream is read by
  event source and stream; it cannot be read as a whole collection.
- **Wait for observer completion** — makes a materialized read include the
  caller's own append; check its result for failed partitions or timeout. For
  the occasional read-after-write, never every append.
- **Whole-collection read** — every instance in one result; small populations,
  admin or diagnostic tasks only.
- **Event-count-capped collection read** — replays a prefix of history, even for
  a materialized model; diagnostics and back-testing, never current state.
- **Snapshots by correlation** — replays one instance grouped by correlation;
  diagnosis only, never a request path. A range or page limit bounds the
  response, not the history each page replays.
- **Materialized window read** — a bounded window of stored instances without
  replay; for lists and grids. No filters, sorting or counts:
  use the sink's native query for those. Align offsets to the window size where
  supported; an unlimited count requests everything.
- **Materialized window observation** — replacement snapshots of one window as
  stored data changes.
- **Observe a collection** — replacement snapshots of the complete collection;
  the first emission holds every instance and filtering happens in the client.
  Small lists only.
- **Watch changesets** — the changed key, resulting state and removal flag per
  change; for refreshing one cache entry or screen item.
- **Decision-consistent read** — guards an append against competing writes; a
  correctness tool, not a cache (see `cratis-chronicle-protect-decision`).

### Chronicle read model storage

- **Index declaration** — a non-unique index on a property, nested property or
  child-element property, declared on the read model; for queries that filter or
  sort on non-key fields. The key is already indexed.
- **Descending and composite indexes** — per-property direction, and an ordered
  set of paths matching a query's filter-then-sort order. C# only.
- **No unique indexes** — enforce uniqueness with an event constraint.
- **Index lifecycle** — shadow rebuilds recreate declared indexes; activation adds missing ones without pruning. Index-only additions do not need replay.
- **SQL sinks** — paths through arrays are skipped with a warning, except a GIN
  index on PostgreSQL; SQL Server orders nested values as text.

### Chronicle observers and delivery

- **Page event count** — limit events per page where configurable; raising it cannot exceed what the path hands over.
- **Page byte bound** — covers event JSON and estimates for recently seen reducer states, once per partition per page. Allow for unknown or grown states, metadata, keys and encoding overhead. An oversized event goes alone.
- **Page delay** — accepted but not applied where available; does not collect fuller live pages.
- **Batch handler** — where supported, combine downstream I/O per reactor page or per reducer partition. Separate reactor handlers have no relative ordering guarantee.
- **Reducer concurrency** — parallel folds across a page's partitions; use one where supported if handler state must not be accessed concurrently.
- **Reactor filters** — by event tag, event source type or event stream type;
  stop non-matching events before a handler runs, instead of a handler that
  discards most of what it receives.
- **Joins** — a joined event updates every matching instance; a mapped event resolves the latest stored event of each joined type. Prefer bounded child or nested state owned by one parent.
- **Conventional mapping** — use matching names and types when enabled; retain explicit rules that change the source or semantics.
- **Lifecycle variants** — use stage-specific projections for diverging shapes or query populations; an entering event activates one variant and removes the instance from its peers.
- **Start at tail** — a new reactor skips existing history on first registration;
  explicit replay still reads history.
- **Once only** — skips a reactor handler during replay; initial catch-up still
  runs it.
- **Replay handler** — replaces a reactor's regular handler during replay.
- **Passive projection or reducer** — computes on read instead of materializing.
- **Not rewindable** — a definition flag only; it does not prevent replay and is
  not a performance lever.

### Chronicle appends and event reads

- **Append many** — one atomic batch, possibly across event sources; for several
  facts from one decision or for imports, instead of one call per event.
- **Paged event reads** (C# only) — forward pages continued by sequence number,
  or newest first; filters apply in storage before the page limit. Capture the
  tail sequence number to bound a traversal.
- **Metadata by locator** — context without payload, at most 500 locators per
  request; when the payload is not needed.
- **Unpaged history read** — the whole matching history in one result; flag it
  for event sources with long histories. Reading forward from a position near
  the tail and trimming locally does not bound the response.

### Chronicle server limits

These are operator settings; a client page bound above a cap needs that cap raised.
See [observer tuning](references/observer-tuning.md) for deadline, message-size,
recovery and concurrency interactions.

- **`liveDeliveryBudget`** — sends oversized live batches to catch-up without advancing the cursor.
- **`maxEventsPerSubscriberCall`** (default 100) — caps catch-up, replay and partition-recovery delivery to client and webhook subscribers, before any paging.
- **`maxEventsPerPage`** (default 1000) — caps declared page event counts, not delivery size.
- **`maxBytesPerSubscriberCall`** (default 4 MiB) — caps the page estimate, not its encoded wire size.
- **`subscriberTimeout`** — shared deadline per delivery; live clamps below Orleans messaging timeouts, background has a one-hour ceiling.
- **`abandonedDeliveryHold`** — fences background retry, catch-up and replay after a gRPC timeout until the original subscriber drains or the hold expires.
- **`maxConcurrentPartitions`** — bounds background job steps together with `jobs.maxParallelSteps`; the smaller wins, neither caps live delivery.
- **`maxConcurrentCatchUpJobs`** — gate catch-up jobs per event store namespace.
- **`maxConcurrentRegistrations`** — gate gRPC reducer/reactor registration per silo before grain or read-model lookup.
- **`maxConcurrentSubscriptions`** — gate projection subscriptions and failed-partition recovery batches together per silo across event stores.
- **`subscriptionReadyTimeout`** — bounds how long the caller waits for an event store subscription to become ready.
- **`idleDeactivationAfter`** — release unsubscribed observers with no work.
- **`durableSubscriptions`** — choose whether to persist subscriptions and release eligible idle subscribed observers.
- **Dormancy** (`dormantAfter`, `dormantKinds`, `maxConcurrentWakes`, `dormantResumeMaxEvents`, `dormantSafetyNet`, `dormantSafetyNetFullWake`) — idle time before release, eligible kinds, wakes per silo, the gap that becomes a catch-up job, and checks and backoff for missed wakes.
- **`statePersistenceBatchInterval`** — coalesce skipped-only cursor progress; fewer writes cost more re-scan after a crash.
- **`writeCoalescingInterval`** — buffer handled counts and follow-up failure writes; zero writes through and can overload queues during replay.
- **`maxRetryAttempts`**, **`backoffDelay`**, **`exponentialBackoffDelayFactor`**, **`maximumBackoffDelay`** — retries without progress before quarantine, the initial wait, its growth on repeated failures and its cap; balance load against recovery lag.
- **`fanOutStrategy`** — `round-robin` keeps partitions sticky to a client; `random` does not.
- **`definitionEvolution`** — `Automatic` applies plans, `PartialOnly` recommends full replays instead, `Manual` recommends partial and full replays.
- **`replayOnDefinitionChange`** — turns on automatic replay for changed reactor and webhook definitions only.
- **Message size limits** — check both ends' send and receive limits; split large append batches rather than only raising limits.

### Arc queries and live queries

- **Finite page with total** — count the filtered matches, order and slice in storage; the count still costs work for a small page.
- **Explicit provider page** — where the SDK leaves composition to the handler, return already sliced items and the pre-slice total.
- **In-memory paging** — where supported, choose only for already bounded results; it cannot reduce the upstream read.
- **Page size and omitted paging** — verify the provider's limits on both paths and enforce an application cap where needed.
- **Stable sort** — choose a unique order or use a tie-breaker where supported; test repeated primary sort values across pages.
- **Live list and single-item observation** — budget full-match state or re-reads; select one item when only it is needed.
- **Live page refresh** — budget page reads and any filtered recount after changes; index the predicate and ordering.
- **Auxiliary observation** — bound supporting sources and suppress page/count propagation on them where supported.
- **Live lifetime** — check when work starts, when subscriptions release it and whether the producer needs separate cleanup.

### Frontend

- **Proxy paging hook** — the generated proxy's paging helper sends page and
  size to the server; it does not slice in the browser.
- **`DataTableForQuery`, `DataTableForObservableQuery` and `DataPage`** —
  server-paged tables with a fixed page of 20 rows; column sort, filter and
  search cover only the loaded page unless `serverQuery` is set.
- **`serverQuery`** — sends sorting as Arc sorting, and filters and debounced
  search as arguments from `toArguments`; the server applies them before paging.
- **`serverQuery.sortFields`** — map a table field to its server sort field when the names differ.
- **`serverQuery.searchDebounceMilliseconds`** — delay search until typing settles; zero sends every change.
- **PivotViewer worker** — filters, groups and sorts off-thread, copying the store and building its own indexes; without a worker these computations run on the main thread.
- **PivotViewer main thread** — extraction, local indexes, filter counts, search, layout and drawing remain local; viewport-limited drawing does not page data. Keep the input small and stable.
- **Query instance cache** — keeps query instances `queryCacheRetentionMs`
  (30 seconds) after the last consumer; a returning observable view reuses its
  subscription, an ordinary query refetches. Suspense hooks use their own cache.
- **Observable transport** — hub mode multiplexes live queries over a pool of
  `queryConnectionCount` connections, capped at four for server-sent events;
  `queryDirectMode` opens a connection per query and can exhaust the browser's
  per-origin connections; polling sends ordinary requests.
- **`observableQueryTransferMode`** (`Delta`) — after the first full result the
  hub sends only collection changes; `Full` resends whole results. Observable
  Suspense hooks do not rebuild collections from deltas.

## Report

Write the report in this order: **Blockers**, **Suggestions**, **Dismissed (with reason)**
and **Verdict**. Write `None` for empty sections. Include a **Not examined:**
line naming unreviewed surfaces, ranges and checks. For each blocker, give its
evidence, concrete consequence and proposed correction.
Use **Changes requested** for a blocker, **Incomplete** if required evidence is
missing without a blocker, **Approved with suggestions** for non-blocking findings
after required checks, and **Approved** when required checks are complete with no findings.
Keep the performance risk label on each finding:

| Risk | Shared classification |
| --- | --- |
| **High** | Blockers: degradation at moderate load requiring correction before merge |
| **Medium** | Suggestions: degradation under load or as data grows |
| **Low** | Suggestions: minor inefficiency |

Use the shared verdict vocabulary. A scale-dependent degradation that must be
corrected before merge is High, with the relevant scale stated.

State each finding's cost, the scale at which it bites, and whether it was
measured or inferred from code shape (see Writing findings in
[the review checklist](references/review-checklist.md)).

## What breaks

- **A shape finding is reported as a measurement.** Reading code tells you the
  shape; only running it tells you the cost. Say which one you have.
- **The finding invents a mechanism.** Report the missing paging, index or batch
  handler by its framework mechanism; do not invent an alternative.
- **A replay cost is judged at development volume.** A projection over a hundred
  seeded events proves nothing about a replay over a production history.
- **Passive is treated as a cache.** Every passive read folds history again;
  frequent reads over long histories belong on a materialized model.
- **A hand-made index is proposed.** It does not carry over to a promoted shadow
  container; declare it on the read model.
- **Every finding is High.** The classification is the value; when all findings
  are urgent, none are.

## How it is proven

Report build and specification results if run. Each finding cites the file and
line and the scale at which it bites; the report says plainly that it reviewed
code shape, naming anything that needs a benchmark to settle.
