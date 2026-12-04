---
name: cratis-performance-review
description: Use when reviewing a Cratis application change for query cost, replay cost, payload size or render scalability. Not for a general correctness review (use cratis-code-review).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-performance-review/SKILL.md -->

# Cratis performance review

Most performance findings in a Cratis application are shape problems, not
hot-loop problems: a projection that has to re-read, a query that materializes
before it filters, a payload nobody uses. They are cheap to fix while the change
is open and expensive once data has grown behind them.

Two things make this stack different. **A projection must be able to replay the
entire history** — a cost that is invisible at development volumes and fatal at
production ones. And **an event is permanent**, so an oversized event is a
storage and replay cost that never goes away.

## Packages covered

| Package | Purpose |
| --- | --- |
| `Cratis.Chronicle` | Observers, projections, reducers, reactors, replay |
| `Cratis.Arc.Core` | Query return shapes and server-side paging |
| `@cratis/components` | `DataTable` paging surface |

Paged MongoDB observations re-read page and total on each change; distinguish
that cost from the retained set in an unpaged observation.

Reverify against the owning product repository before asserting a framework
behavior this file does not already state.

## Route near misses

- General correctness and maintainability: use `cratis-code-review`. Its
  performance section is the pass-by list; this skill is the focused one. When
  both have run, do not restate the same finding twice.
- Adding paging rather than judging it: use `cratis-arc-page-query` (in `cratis/arc`) from
  `cratis/application`.
- Security or data exposure: use `cratis-security-review`. An over-fetching
  payload is a finding for both — say which lens produced it.

## Inspect the diff

Read [the review checklist](references/review-checklist.md) for Chronicle, store-backed queries, commands, .NET and React. Follow the changed caller path from the data source to the client, and stop a finding where the evidence stops.

## Step 6 — Report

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

Use the shared verdict vocabulary, not a separate performance verdict. If a
scale-dependent degradation must be corrected before merge, classify it as High
and state the relevant scale rather than leaving a blocker under Medium.

**Say what the finding costs and at what scale.** "This is slow" is not
actionable; "this scans the whole collection on every page load, so it is fine
at hundreds of rows and not at tens of thousands" is. Distinguish measured cost
from code-shape inference; use the shared scope line to name unmeasured behavior.

## What breaks

- **A shape finding is reported as a measurement.** Reading code tells you the
  shape; only running it tells you the cost. Say which one you have.
- **The finding invents a paging mechanism.** Report the missing paging; do
  not invent an alternative to the framework mechanism.
- **A replay cost is judged at development volume.** A projection over a hundred
  seeded events proves nothing about a replay over a production history.
- **Every finding is High.** The classification is the value; when all findings
  are urgent, none are.

## How it is proven

Report build and specification results if run; missing required evidence makes
the verdict Incomplete unless there is already a blocker. Each finding cites the file and line and states the scale at which it bites; and the
report says plainly that it reviewed code shape rather than measured behavior,
naming anything that would need a benchmark to settle.

For MongoDB snapshots, prefer native driver filters. Provider-backed `AsQueryable()` is the exception for Arc-composed finite paging. Check that filtering and paging reach the provider before materialization; wrapping an already materialized list cannot restore translation. Use `Observe` for an observable query.
