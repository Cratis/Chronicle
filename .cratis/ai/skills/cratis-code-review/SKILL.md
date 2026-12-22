---
name: cratis-code-review
description: Use when reviewing changed Cratis application or platform code for architecture, conventions, decision safety and specification coverage beyond what the build, analyzers and lint enforce. Not for a focused security audit (use `cratis-security-review`), a scalability analysis (use `cratis-performance-review`), planning review passes and rounds (use `cratis-engineering-review-rounds`) or reviewing the model itself (use `cratis-modeling-review-event-model`).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-code-review/SKILL.md -->

# Cratis code review

## Contents

- What a review is
- When to use it
- How gates and review divide the work
- Default path
- Review catalog
- Report
- What breaks

## What a review is

A review reads a change, not the files it touches, and separates what must
change before merge from what could improve. It uses gate evidence for what
the build, analyzers, lint and specifications can prove and reviews what they
cannot. Don’t duplicate gate output as code findings. A pre-existing violation on a
line the change did not touch is a note, never a blocker.

Keep two kinds of finding apart, because mixing them costs the reader's trust
in the findings that matter:

- A **contract** is behavior the framework enforces or depends on, such as how
  a command declares its handler or how a read feeds a protected decision.
  Reverify it against the owning product's documentation before asserting it;
  never infer one from a single call site.
- A **convention** is a house default, such as the slice folder shape or one
  file per slice. Report a breach as a convention, never as "the framework
  requires this".

## When to use it

| The task | Use |
| --- | --- |
| Review a change for architecture, conventions, decision safety and specification coverage | This skill |
| A focused authentication, authorization, data-exposure or event-sourcing security audit | `cratis-security-review` |
| A focused Chronicle, database, backend or frontend scalability analysis | `cratis-performance-review`; the performance items here are only those visible in passing, so do not duplicate its findings when both ran |
| Scheduling review passes, rounds and re-reviews | `cratis-engineering-review-rounds` |
| Reviewing the model itself | `cratis-modeling-review-event-model` |
| The change raises or pins Cratis packages, tools or images | Also read `cratis-platform-upgrade-application` for version pairing, pinning and upgrade order, and the matching `cratis/migrate/components-<from>-to-<to>` profile when it crosses a Components major |

## How gates and review divide the work

- **Code analysis ships with the SDK.** Each SDK that has Cratis code analysis
  runs it in the build or the linter, next to the APIs it protects. Its
  diagnostics catch API misuse; this review catches what they cannot. See Code
  analysis in your language reference for what is enabled and how.
- **Severity decides what a green build proves.** Errors and warnings fail a
  zero-warning build. Informational diagnostics never do, so a clean build does
  not prove those advisories were addressed; read them in the build output.
- **Some checks depend on configuration.** A rule that needs type information,
  an opt-in rule or a stricter preset proves nothing when the gate runs a
  lighter configuration. Confirm what the gate runs before counting a check as
  proven.
- **A suppression is a decision.** Disabling a diagnostic or lint rule without
  a reason stated in the change hides exactly what the gate exists to catch.
- **Generated code is output.** Generated proxies and artifacts are never
  edited or hand-copied; a wrong one is fixed at the declaration that produces
  it (`cratis-arc-generate-proxies`).

## Default path

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.
For frontend changes, use the frontend language reference.

1. **Scope the change.** Write down the commit range or diff, every changed
   file, and whether it is application code or platform and library code.
   Done when the range and file list are recorded; feedback on a dirty tree is
   never reusable approval.
2. **Read authorized gate evidence.** Use the review brief’s results for the
   reviewed inputs and their dependencies; the `criticality-tiers` rule and
   `cratis-engineering-ci-gates` identify the required checks. The read-only
   reviewer does not execute commands. Record a verified required failure as
   a blocker and identify any unrelated baseline failure as such. If a result
   is absent, stale or cancelled, list it as missing evidence under **Not
   examined**, not as a failure. Continue checks that do not depend on that
   result. Done when each required gate is accounted for.
3. **Read what the gates pass silently.** Informational diagnostics on changed
   code, suppressions the change adds, and checks the gate configuration skips.
   Done when each is accepted with a reason or recorded as a finding.
4. **Walk the review catalog** for the kind of change, using your language
   reference for exact names. Done when every area the change touches is
   checked or named under **Not examined**.
5. **Classify and report.** Sort findings into blockers, suggestions and
   dismissed, then write the report below. Done when the verdict follows from
   the sections.

## Review catalog

Each line names what to look for and, where it is not obvious, when it blocks.
Exact attributes, decorators and diagnostics are in your language reference.

### Gates and code analysis

- **Required gates:** verify passing evidence for the tier and changed inputs;
  a known failure blocks, while missing evidence makes the review Incomplete
  unless another blocker already determines the verdict.
- **Informational diagnostics:** each one on changed code is read; it blocks
  when it marks a correctness risk the change leaves unaddressed.
- **Suppressions:** a new suppression of a warning or error without a stated
  reason blocks.
- **Configuration-dependent checks:** counted only when the gate's
  configuration enables them.
- **Generated code:** a hand edit blocks; the fix belongs in the source
  declaration.

### Application architecture

Skip this section for platform or library code.

- **Slices** (convention): each slice is its own folder under module and
  feature with its backend artifacts together, and the namespace or package
  mirrors the path. No top-level wrapper folder that groups all features, and
  no technical layer folders.
- **Commands** (contract; `cratis-arc-declare-command`): the decision
  lives with the command. A business refusal is returned as a validation result,
  comes from a validator, or is an error the SDK marks as a validation failure;
  any other thrown error becomes an unexpected-error outcome, not a refusal.
  By default, data the decision needs arrives before the handler runs: as a
  read-model parameter, as an aggregate the SDK injects, or from the command's
  provide step. A handler may still call services or load state itself; the
  language reference says what that leaves unguarded and which reads are
  findings.
- **Validation** (convention; `cratis-arc-validate-command`): validation
  rejects malformed or disallowed input; it does not make the business
  decision.
- **Events** (contract; `cratis-chronicle-evolve-event`): an immutable,
  past-tense fact with just its data and no large payload. Never renamed or
  reshaped in place; a new generation with a migration instead. Appended with
  the stable, non-personal source identifier of the affected instance.
- **Values** (convention; `cratis-fundamentals-concept`): domain values
  are concepts, not raw primitives. A single-value wrapper without the concept
  base is a finding when it is concept-shaped; a genuine transfer shape is not.
  An identity that is an event source uses the SDK's typed source identity
  where the SDK has one.
- **Read side** (contract; `cratis-chronicle-project-view`): projections
  consume events, never read models. Mapping relies on its defaults instead of
  restating them. Projection and observer identities stay stable once deployed.
- **Queries** (`cratis-arc-expose-query`): published through the SDK's
  query declaration, never a raw web-framework route. A growable list is paged
  on the server (`cratis-arc-page-query`).
- **Reactors** (contract; `cratis-chronicle-react-to-fact`): stateless. A
  reactor that appends events or executes a command states what replay does,
  either running once only or through a replay handler, because otherwise a
  replay repeats the side effect.
- **Cross-source rules** (`cratis-chronicle-constrain-append`): a rule
  across event sources, such as uniqueness, is a constraint, not a read
  followed by a check.
- **Authorization** (`cratis-arc-authorize-request`): no declaration is
  both anonymous and restricted, and a new command or query states its access
  deliberately.
- **Personal data** (`cratis-chronicle-protect-personal-data`): personal
  values are marked on the event and on each read-model property that projects
  them; a secret-looking command value is excluded from the audit record.
- **Tenancy** (`cratis-arc-isolate-tenant`): tenant-bound state is never
  cached where another tenant can reach it.

### Model-backed slices

Apply the `general` rule’s opt-in test: an explicit Screenplay or Stage request,
existing `.play` source or a configured `mcpServers.screenplay.root`. Tool
installation, a selected profile or an empty folder does not qualify. Do not demand a model
for code-first work. With `modelFirst.frozen: true`, work code-first and use
committed `.play` as accepted evidence, not as a mandate to add or change a
model; unnamed models must be left untouched.

- **Contract conformance:** for a slice governed by an opted-in model, trace
  changed commands, facts, rules, read models and specs to its accepted `.play`
  contract. New modeled behavior needs a counterpart; do not rewrite the
  contract merely to match the code. Infrastructure, clients, adapters, code
  attachments, handlers and documented gaps may live in code; they must not
  substitute for a modeled rule or weaken authorization or personal-data
  protection to make it render.
  For frozen contracts, report a discrepancy against the accepted examples,
  not a demand to edit the model.
- **Prose against executable parts:** a description or doc that contradicts a
  spec or mapping is a defect to report; the executable part wins
  (`cratis-platform-deliver-slice`, `references/contract-reconciliation.md`).
- **Business question:** ask in plain business language whether the behavior is
  right at all for its user, grounded only in the accepted contract, model or
  issue. Never invent a requirement; report an open finding as a question anchored to
  one element (`cratis-modeling-review-event-model`, `references/business-review.md`).
  Code that breaks a requirement the accepted contract or issue states is a blocker.
- **Managed output:** block hand edits to Stage-managed files or their markers;
  customization belongs in the designated extension points (`cratis-stage-render-slice`).
- **Derived specs:** block removal or weakening of assertions that would leave
  an accepted model outcome unproved.
- **Model changes:** record them and hand them off for independent model review
  (`cratis-modeling-review-event-model`); review surrounding code here. If the
  contract or model-review guidance was unavailable, name that under **Not examined**.

### Platform and library changes

- Follow the `framework` rule: keep the existing package layout and check the
  effect on public contracts and their consumers.
- An uncited behavior change on a wire or trust-boundary surface blocks
  (`published-contracts` rule).
- Use the remaining catalog sections only where they apply.

### Decision safety

Owned by `cratis-chronicle-protect-decision`; see Decision safety in your
language reference.

- **Protection present:** a decision that depends on state read before it
  appends is protected against concurrent writers by the SDK's mechanism. A
  decision that can commit on stale state blocks.
- **Downgrades and bypasses:** every weakening of protection, project-wide,
  per command or per read, states a real reason; one without a reason blocks.
  Restating the default is a suggestion.
- **Appends:** a command returns its events instead of appending immediately,
  because an immediate append cannot be rolled back after a decision conflict.
- **Proof:** decisions are specified by direct calls with supplied state; an
  application-owned guard gets one application-level admission specification,
  not race scenarios that re-prove platform behavior.

### Dependencies, state and logging

- **No service locator:** dependencies are declared and injected, never
  resolved from the container inside domain code.
- **Lifetimes:** declared with the SDK's convention or marker where that
  suffices, not by hand registration.
- **No captive dependency:** a singleton never holds a scoped or tenant-bound
  dependency such as the event store, a database handle or a keyed read model;
  that type is scoped or transient instead. A captive dependency blocks.
- **Sets of implementations:** come from type discovery where the SDK has it
  (`cratis-fundamentals-type-discovery`), not a hand-maintained list.
- **Shared state:** no mutable state shared between commands, reactors or
  requests.
- **Logging:** structured, and kept out of domain decisions.

### Frontend

- Command dialogs and data-only dialogs use Cratis Components, never a vendor
  or hand-rolled modal.
- Colors come from theme tokens, never hard-coded values; no forced-priority
  override without a justifying comment (`cratis-components-theme-application`).
- Components live in the slice folder; no barrel that re-exports one
  component, and no technical grouping at feature level.
- View models are plain classes with no UI-framework hooks
  (`cratis-arc-react-separate-view-model`).
- Commands and queries are called through generated proxies.
- A contract change is reviewed as: regenerate the proxies, then type-check
  the frontend. The slice layout is a convention: it does not enforce
  dependency boundaries and does not wire host or provider setup, routes or
  composition, so review those explicitly. A type several slices share is
  declared once, at the feature root or another shared location, never copied.

### Performance, in passing

Flag only what a reviewer can see without measuring:

- A projection joining on a read model; a reactor re-querying the event log
  instead of using the event's own data.
- A new projection that could not replay all earlier events; events carrying
  large blobs.
- A query that does not filter on an indexed field, a growable list without
  server-side paging, or a collection loaded only to count it.
- An N+1 pattern; a response payload with fields no client reads.
- A growable list rendered in full on the client.

### Specification coverage

Owned by `cratis-specifications-isolate-behavior` (direct specs) and
`cratis-specifications-exercise-backend` (backend scenarios); see
Specifications in your language reference for the assertion names.

- Direct specs cover the consequential decisions; backend scenarios cover only
  obligations that depend on the pipeline, dispatch, mapping or constraints.
- Every state-changing command has a happy-path spec. Every validation rule
  and every business refusal has a failure spec. A pipeline validation spec
  proves the intended rule rejected the command: check both refusal and the
  expected rejecting finding or rule-specific outcome, using a member, reason
  or constraint name as appropriate. A generic failure or a warning for the
  intended member does not prove the rule rejected it.
- Every constraint has an event scenario that asserts the violated constraint
  by name.
- Presentation message strings are not asserted by default; exact wording is
  asserted only when it is the specified behavior and the spec name says so.
- Nothing trivial is specified: an accessor, a constructor pass-through, a
  delegation.
- No specification sleeps to let the system catch up.
- A removed or weakened assertion names the spec that still fails on the same
  regression.

A verified gap in required coverage of changed behavior blocks. If the
coverage exists but its gate result is unavailable, report missing evidence.

## Report

Write the sections **Blockers**, **Suggestions**, **Dismissed (with reason)**
and **Verdict** in that order, writing `None` for an empty one, plus a **Not
examined:** line naming unreviewed paths, surfaces, ranges and checks. Each
blocker gives its evidence (file and line), concrete consequence and proposed
correction.

| Verdict | When |
| --- | --- |
| **Changes requested** | There is a blocker |
| **Incomplete** | Required evidence is missing and there is no blocker |
| **Approved with suggestions** | Required checks are complete; only non-blocking findings |
| **Approved** | Required checks are complete with no findings |

Correctness regressions, broken contracts and missing coverage of changed
behavior are blockers when they need correction before merge. Style
preferences and maintainability improvements without such a consequence are
suggestions.

For a quick review, report the few findings that matter most and say what was
not reviewed. For a follow-up round after blockers were fixed, review only the
delta and carry prior findings forward.

## What breaks

- **The review restates the compiler.** Gate output is evidence, not a second
  set of code findings. Missing gate evidence is not a verified failure.
- **Every finding is blocking.** The distinction is what makes the report
  actionable; if everything blocks, nothing is prioritized.
- **A convention is reported as a contract.** Calling the slice folder shape a
  framework requirement loses the reader's trust for the findings that are
  contracts.
- **A green build is read as proof.** Informational diagnostics and checks the
  gate configuration skips were never read, so the advisories they raise ship
  unexamined.
