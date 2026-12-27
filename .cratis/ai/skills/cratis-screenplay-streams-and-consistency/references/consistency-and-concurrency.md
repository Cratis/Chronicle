<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/consistency-and-concurrency.md -->
# Consistency and concurrency

## Contents

- 1. Invariant table (fill before writing constraints)
- 2. Where a rule can be enforced
- 3. Record each state-dependent rule that the model cannot enforce
- 4. Concurrency scenarios
- 5. Three different guarantees (do not conflate)
- 6. Lost acknowledgements
- 7. Ordering
- 8. Projection lag and rebuild
- 9. Corrections and backdated facts
- 10. Specification limits
- First append into a scope

Use this file to place every business rule where it can be decided, and to record the rules
the model cannot enforce. Stream-id formatting and routing checks classify facts; they never
protect a decision (see [stream-id rules](stream-id-rules.md)). A consuming host must admit each
construct below or refuse the model; confirm with `screenplay export` and the target's own
admission check.

## 1. Invariant table (fill before writing constraints)
| # | Rule (business words) | Data it needs | Decided atomically where | Screenplay construct | Status | Race / retry outcome |
|---|---|---|---|---|---|---|
| 1 | an email belongs to one member | email on `MemberRegistered` | append-time constraint, whole sequence | `constraint UniqueMemberEmail` | enforced | second registrant rejected with the fixed message |
| 2 | one active enrollment per member and course | courseId + memberId | append-time constraint | composite `unique … released by` | enforced | racing enrollments: one rejected |
| 3 | an enrollment is recorded once | enrollment stream history | append-time constraint | `unique event MemberEnrolled` | enforced | append rejected either way; the target tells a true retry (same operation key, same payload: return the original outcome) from a conflicting request on the same stream (different payload: reject) |
| 4 | enrollments never exceed capacity | count over enrollment streams + course capacity | **not in the model** | `reads CourseAvailability` + `require … message "The course is full"` as stated intent; slice `description` + `STATE.md` | recorded (NOT enforced) | concurrent enrollments can overbook; the enrollment-to-course fan-in cannot be guarded, so redesign it ([count limit](#limit-a-count-across-event-sources) or §3 options a/b) |

Status describes how the model treats the requirement:
- `enforced`: a supported construct the model declares covers the rule and every write path
  that can break it;
- `recorded`: a true requirement the model cannot enforce (NOT enforced in the model today);
  the target must, and the row names the target construct;
- `eventual by choice`: the business accepts temporary disagreement; name detection, the
  compensating fact and the consequence that remains possible.

`enforced` is a declaration, not a runtime test result. Chronicle checks a constraint at append
and updates the index after commit; index and append storage are not crash-atomic. The kernel
retries a failed index update a bounded number of times, then leaves it pending. A pending index
refuses a *later* governed append with `ConstraintIndexUnavailable` and writes none of its
events. Retry that request unchanged, with its original idempotency keys and caller-controlled
backoff; never replay a known committed request as new work, and never retry a uniqueness or
concurrency violation as if it were index downtime. Chronicle joins a multi-property claim into
one index value with a separator, so distinct tuples can collide when a value contains it; add
a separator-containing case to the target tests when values are free text. Record which
provider produced each test result and repeat the competing-claim, failure/recovery and
separator cases when the provider changes.
Per row, cite the exact construct or description address and the scenario names. On a model
extracted from existing code, keep the code location as evidence and separate an observed
check from verified atomic protection.

## 2. Where a rule can be enforced
| Rule depends on | Place | Notes |
|---|---|---|
| one command property | concept `validate` (format) or command `validate` | every failed rule rejects, whatever its severity |
| several command properties / constants | `require` | runs after property rules, before production |
| a value across all sources | `unique <prop> on <Event>` | value owned by one source; same source may re-claim |
| a fact at most once per source; mutually exclusive facts | `unique event` (+ `released by`) | covers simple lifecycle transitions |
| state-dependent rule (balance, capacity, "only if approved") | eligible `reads` + `require` under `command reads protected` | required absence rejects; matching intervening facts conflict. Payload-key fan-in, joins, reducers and other refused shapes remain target gaps |
| a view (read model) | unguarded materialized reads are not protection | command reads without `command reads protected`, and reaction trigger reads, are unprotected; semantic Host/executor evidence is not generated-app protection |

## 3. Record each state-dependent rule that the model cannot enforce
Never accept the caller's copy of the state: `currentStatus Status` on the command with
`require currentStatus == "approved"` protects nothing, and neither does a boolean attestation
input (`confirmsX == true`) standing in for the rule. Never move the rule into `handler` or
`implementation hint` prose; prose alone leaves the rule unenforced in rendered scope.
A per-request `provide` value is not a protected decision read. A provider query runs once
per request, but that snapshot carries no read/append conflict check. Use a protected `reads`
for a decision invariant, not a query-backed `provide`.

For eligible command reads, declare `command reads protected` at the application root.
A missing instance or refused key rejects with `Validation` and `<ReadModel> does not exist.`
Refused text keys are empty, whitespace-only, padded with whitespace, exactly `*`, or
contain `#`; the same checks apply to text parts of a composite key.
A command that declares protected reads must not also declare `concurrency` (PLAY0783).
Productions may still target other sources with `for`; a protected read conflicts only with
later facts of a type the view handles, appended for the read's own key.
Retain absence/conflict specifications and verify whether the selected renderer preserves protection.
Semantic Host/executor support has separate severity and outside-append limits. A payload-keyed
fan-in such as the course-capacity example remains refused; the preamble is not a
blanket admission of arbitrary projections. A count limit can often be remodeled so that it is
admitted: see [Limit a count across event sources](#limit-a-count-across-event-sources).

For a model without opt-in or a refused shape, write stated intent and mark it unenforced.
- `reads <View> as x by …` plus `require <expr over x> message "…"` on the command (the
  `StateChange` slice in `streams-example.md`). Binding reports PLAY0271 / PLAY0268; that is
  expected in design mode, so keep the lines. Do not remove them to pass a tool.
- Slice `description`: one short marker per rule, `NOT enforced in the model today; target: <mechanism>`.
- Slice fenced `documentation`, one block per rule:
  - Requirement: the business rule in business words.
  - Status: NOT enforced in the model today.
  - Decision inputs: the authoritative facts or state.
  - Missing guarantee: why the construct does not protect the decision.
  - Race consequence: what two individually plausible commands could jointly violate.
  - Intended enforcement: the target mechanism ("Target realization" below), or the options awaiting agreement.
  - Business outcome: what a rejected, delayed or compensated request means.
- A `STATE.md` row with owner and revisit condition. A general note "some state rules are
  unsupported" does not replace these per-rule blocks.
- A specification written as a business question when the model cannot run it; do not count
  it as passing.

Options to discuss with the domain expert (decide, do not assume):
a. **one stream is the boundary**: put the decision on the stream that owns the state (often a
   different identity choice) and enforce it in the target with a concurrency scope with an explicit [first-append expectation](#first-append-into-a-scope);
b. **reservation by identity**: if the scarce things can be named (seat 1..N, slot at 09:00),
   give each its own identity and use uniqueness, after checking it expresses the invariant;
c. **accept and compensate**: allow the over-commit, detect it in a view or automation and
   record a compensating fact (`EnrollmentWaitlisted`); only when the business agrees.

**Default Arc realization:** Take a plain read-model parameter in `Handle()` under read protection `On` (the default in projects referencing `Cratis.Arc.Chronicle`). Use `Provide()` when the decision first needs data acquired or combined; the same enrollment applies. Keep the validator for input rules: a read model in a validator is an opt-in early-feedback hint that guards nothing. Let Arc infer an unambiguous key; use `[LookUpBy(nameof(Property))]` when you need to select a specific command property. Chronicle folds the state from the event log and guards it through commit. If relevant facts change after the read, Arc reports a concurrency violation. A materialized or passive read without a guard does not protect the decision; plain parameters are unguarded under `Off` and `Measure`.

Supported shapes include a projection keyed directly by the event-source ID, a declared per-stream model bound to the command's route, and an unfiltered reducer with no constructor dependencies other than `ILogger<T>` (self-reducing models are exempt from that constructor restriction). For per-stream models, every writer must use the declared route.

**Choose an explicit decision read only when** supported parameters can't express an otherwise guardable key or stream ID. Take command-aware `IDecisionReads` or `DecisionRead<T>` in `Handle()`; justify the `ARCCHR0040` suppression and link to the tracking feature in code. Keep an existing advanced `[ProtectedDecision]` only where its individual opt-in is needed outside `On`. For a hand-authored Chronicle append outside Arc, pass the detached decision read as `guardedBy`, or enroll the read in the unit of work that commits the append.

A read with joins, children, nested sources or **event-property routing** (fan-in from many streams by a payload reference) cannot be made safe by changing how it is injected. A guard on the referenced source does not see appends on the contributing sources. For those shapes and other refusals, choose state on its owning stream (a), reservation by identity (b), or business-approved compensation (c). Record the rule as **NOT enforced in the model today** and state the race consequence (see [Chronicle boundaries](chronicle-boundaries.md)).

Before claiming protection in a hand-authored application, check that the actual Arc Chronicle adapter, Chronicle client, server and storage provider are compatible, separately from any Stage scaffold; prove the read/append race on the selected target. `ARCCHR0040` is advice about parameter style, not evidence of protection.

**Stage-rendered applications:** Keep the scaffold-managed dependencies and check that Stage admits the modeled read. Arc's support for a hand-authored read does not prove the renderer can lower the same shape. Never infer protection from `.play` `reads` + `require` alone or weaken the rule to render.

### Limit a count across event sources

A member may hold at most three loans, but each loan is recorded on its item. Do not count the
item events through a payload key (`PLAY0781`, reason `payload-key`), and do not key that view
by `$eventSourceId`: it then counts per item. Let one command record a fact on each source, and
count the member's own facts:

```play excerpt
command BorrowItem
  itemId   ItemId identifier
  memberId MemberId
  reads ItemLoan as item by itemId
  reads MemberLoans as loans by memberId
  validate
    require item.onLoan == false
      message "The item is already on loan"
    require loans.active < 3
      message "A member may hold at most three loans"
  produces ItemBorrowed
    for itemId
    memberId = memberId
  produces LoanTaken
    for memberId
    itemId = itemId

projection MemberLoansProjection => MemberLoans
  no automap
  from MemberRegistered
    id     = $eventSourceId
    active = 0
  from LoanTaken
    increment active
  from LoanReturned
    decrement active
  remove with MemberRemoved
```

- When two borrows for the same member decide at the same time, the second returns `Conflict` /
  `DecisionStateChanged` and records neither fact. The caller sends it again for a new decision.
  Two borrows for different members and different items do not conflict.
- Only commands that make the read and require the limit are guarded. A reaction, an import or
  another command that appends `LoanTaken` can exceed it.
- A protected read refuses a missing row, so the registration fact must create it with
  `active = 0`.
- Protect the count itself: one registration per member and per item, no member removal while
  loans are active, no item removal while it is on loan, and a return only by the borrower.
  A return records `ItemReturned` on the item and `LoanReturned` on the member, also in one command.
- Loans recorded only on items before this change are not counted; backfilling the member facts
  is separate work.
- The reference evaluator runs this model and its race. That does not prove a target: check that
  Stage admits it, and prove the race on the target.

The Screenplay command documentation has the complete model with specifications, under
"Limit a count across many event sources".

## 4. Concurrency scenarios
For each enforced or recorded rule write three short scenarios:
- **race**: two commands for the same claim at the same moment -> which one wins, what the
  loser sees. With constraints: one append commits, the other is rejected. Note: Chronicle
  checks uniqueness before the commit and updates the index after it; a failed index update leaves the
  index pending and is not rolled back; do not call that an
  atomic index-and-append guarantee.
  When a command's protected read changed and its uniqueness constraint is violated in the same
  commit, the observable refusal is the constraint refusal, not the concurrency conflict: assert
  the constraint's message in the `then` expectation. For a value claim, seed it on another source; for a once-only event, repeat the attempt on its own source. If a claim can be released, also assert it can be reclaimed. Keep required-absence and decide/commit conflict cases for protected reads.
- **retry** (same request and operation identity, after a lost reply) -> must not record a
  second occurrence, without blocking a different legitimate operation. A once-only fact uses
  `unique event`; a repeatable operation needs an operation identity and target-side
  idempotency. Say which guarantee the model actually supplies.
- **duplicate intent** (same business intent, new identifier) -> caught only by a
  property constraint over the business key, or not at all; decide which.
Chronicle applies optimistic concurrency to appends by default; the `concurrency` block
narrows the scope (eventSource, sourceType, streamType, streamId, events). It does not bind
in the executable model; it documents intent for the target.

See [First append into a scope](#first-append-into-a-scope).

## 5. Three different guarantees (do not conflate)
| Guarantee | Meaning | Screenplay evidence |
|---|---|---|
| once-only event occurrence | the fact exists at most once per source (or value) | `unique event` / `unique … on` + violation spec |
| idempotent command handling | repeating a request yields the same outcome to the caller | target behavior; the model shows a rejection, the target maps "already has the event" to success where intended |
| exactly-once external effect | the outside world sees the effect once (email, payment) | cannot be shown by the model |

## 6. Lost acknowledgements
The append may commit while the reply is lost. The caller retries. Decide per command:
- **same request**: same stable operation key (or stream identifier) and same payload ->
  `unique event` rejects the append; the target compares the payload and returns the
  original outcome to the caller (idempotent handling);
- **conflicting request on the same stream**: same key, different payload -> a real
  rejection the caller must see; never report it as success;
- **new identifier** -> duplicate unless a business-key constraint exists.
The model shows only the rejection; payload comparison and outcome replay are target
behavior. Write the answer in the slice `documentation`.

## 7. Ordering
- Within one source, facts are in append order. Across sources, do not assume an order
  unless a single sequence guarantees it in the target; views combining sources must tolerate
  any arrival order (a child before its parent). Pin that order with `given <ChildEvent>`, then `given <ParentEvent>`,
  then `then readmodel`; also cover a given child followed by `when append <ParentEvent>`.
  The reference evaluator defers the child until its original parent exists. A parent
  that never arrives leaves the child absent; an ambiguous parent still fails closed.
  This is reference execution, not a Chronicle runtime/race proof. Use `cratis-screenplay-specify-outcome` to run the outcome specifications.
- Constraints are evaluated in append order, including earlier appends of the same command.

## 8. Projection lag and rebuild
- Views are built after the append; a screen may show the previous state briefly. An
  unguarded materialized view is never a protected decision input. A passive read is fresh
  computation, and only a guarded decision read on an admitted projection shape (section 3)
  protects the interval between reading and appending.
- A rebuild replays every fact, old generations included: projections must handle every
  shape still stored, use only event data and `$eventContext` values (never "now"), and keep
  side effects out of projections.
- A todo list rebuilt from history must not re-trigger work that already finished (its
  closing facts are history too).

## 9. Corrections and backdated facts
- Facts are immutable in the model. A wrong business fact is corrected by a new fact the
  business names (`ResultCorrected`, `PaymentReversed`), and views apply it. Chronicle
  redaction and crypto-erasure exist for compliance only (prohibited content, erasure
  obligations): separately authorized operational work, not domain undo and not a scenario step.
- In projections, `$eventContext.occurred` is the fact's occurrence time supplied by the runtime. Chronicle falls back to append time when no occurrence time is supplied. Neither timestamp determines replay order; the log's sequence records append order.
- Model a distinct business-effective date as payload when it can differ (for example, a correction effective from the start of the billing period). Decide which date each view and rule uses; a backdated value does not move the fact earlier in the log.

## 10. Specification limits
- A spec can show a source re-claiming its own value, a `unique event` violation and a collision
  between two different sources: `for` on `given` events establishes a claim on one source
  and attempts the same value on another (see [the worked example](streams-example.md)). It is
  a sequential history, not a race proof. Count a specification result only from a reference
  run or rendered tests; see `cratis-screenplay-specify-outcome`.
- Constraint violation messages are fixed strings: copy them exactly into `then error`.
- For every value constraint write a competing-claim spec (one source owns the value, a
  different source attempts it) using `when <Command>` with the earlier fact as `given`.
  Repeating the same source tests another rule (re-claim). When release is declared, also
  cover release followed by a claim from another source.
- These are sequential histories. They do not run simultaneous commands or prove race safety;
  concurrent execution and failure-recovery tests belong to the target implementer, reported
  separately.

## First append into a scope

Capture the scope's tail before reading the state used for the decision. For opening a new source or partition, use `ConcurrencyScopeBuilder.ExpectingNoMatchingEvent()` on that append, or a `unique event` constraint when the fact must be once-only for every writer.

- **Caller-supplied, narrowed scope:** an unavailable tail means no matching event may exist. An empty or wildcard-only scope does not check anything unless you explicitly request an empty-log expectation.
- **Strategy-issued scope:** the default optimistic strategy skips the first check. Choose `ConcurrencyOptions.CheckFirstAppendIntoAScope` when every scope resolved by that strategy must check the first append.

Prove the chosen protection against Chronicle with concurrent first appends: one commits and the other is rejected. For a concurrency scope, require `IAppendResult.ConcurrencyCheckPerformed`; an unchecked append may also succeed. These choices do not follow automatically from a rendered model.
