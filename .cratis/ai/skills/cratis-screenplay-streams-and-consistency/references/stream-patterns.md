<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/stream-patterns.md -->
# Stream patterns

## Contents

- Identity and event-membership review
- Interpret the evidence
- Event meaning is a separate check
- Contrasting examples
- Boundary decision tree
- Red flags that the boundary, not the volume, is wrong
- Boundary patterns by domain
- Core rules that bear on stream design
- Growth and snapshots
- Short lifecycles
- Consistency questions per stream
- Constraint scope and what it implies for stream choice
- Decision-scoped consistency (note)
- Optional event data
- Interview and review questions

An event-source instance is one business identity's history. Select that instance with
`for <identifier>` on each `produces`; use `$eventSourceId` in projections and `for "<id>"`
in specifications. A named `stream` classifies facts within the instance; it does not set the destination.

Composite stream keys declare `streamId` with two or more
named scalar parts and map every part on routes (specification parts are literals).
Scalar forms remain valid. See [stream-id rules](stream-id-rules.md) for valid literals.
Protected concepts cannot be key types/parts or mapping
sources (PLAY0515); choose surrogate keys and keep protection in payloads.
Canonical encoding formats parts, escapes `%`/`|`, and joins in declaration order;
never split hand-joined legacy text by guesswork. A stored key-schema change needs
a new stream identity or migration.

## Identity and event-membership review
Start from the business instance, then choose its representation. A generated id can name a
real instance; a readable constant can hide a collection. Write one sentence per identity
concept:

> `EnrollmentId`: one stream per enrollment of one member in one course; it answers "what is
> the state of this enrollment?"

For every affected identifier:
1. Name the instance and its lifecycle.
2. Inspect every producer and destination that can write its history, including reactions and
   captures, not only event declarations.
3. Explain how each event changes or records that instance's history.
4. List cross-stream references (payload properties) and the consumers that need them.
5. Decide: retain, split, model a view instead, or leave unresolved pending a named answer.
   Record a short reason and the invariant a split would affect; do not build a second catalog.

Facts about another thing go on that thing's stream with a reference as payload
(`MemberEnrolled` carries `courseId` and `memberId`). A view over many streams is a projection
keyed by the reference (`from MemberEnrolled key courseId`), never a shared stream.

An omitted `for` on inline `produces event` infers the command identifier; if no identifier
is declared, an explicit `for` is required. Plain `produces` does not infer a destination
from the identifier declaration. A plain omission can inherit a bound
command destination established by another production; if none binds, executable execution
requires an allocated identity from the request. Prefer explicit `for` so neither is accidental.
`PLAY0470` requires every event production to state `for` when any explicit destination
isn't the identifier or when both inline and plain productions omit `for`. See
[destination repairs](destination-repairs.md) before choosing destinations for an invalid model.

Prefer an identifier the caller chooses before the first attempt: it is also the retry identity.
A fresh allocation per retry (including `generated identifier`) can create a second history.
Never use personal data as the identifier (see [Chronicle boundaries](chronicle-boundaries.md)).

### Event-by-event identity check (record the result)
Do not stop at the identity concept's name. Walk every event, command production, reaction and
capture that writes to the identifier and fill one row each:

| Event | Written by (command, reaction, capture) | How it changes or records this instance's history | Belongs? |
|---|---|---|---|
| `MemberEnrolled` | `EnrollMember` | records the enrollment decision | yes |
| `CourseSeatsAdjusted` | `AdjustSeats` (same identifier) | changes the course, not the enrollment | no: move to the course stream |

Then decide per identity, with a reason and the invariant a split would affect:
- **retain**: every event is a fact about this instance, however long the history;
- **split**: some events have another lifecycle or decision owner; name the new identity and
  re-check every rule and reference that crossed the split;
- **view instead**: the "stream" is really a collection or report; keep facts on the real
  instances and build the combined view by projection;
- **unresolved**: record the question, the person who can answer and the default taken meanwhile.

## Interpret the evidence
| Observation | Investigation and possible decision |
|---|---|
| Events describe one business instance | Retain, however long the history. |
| Parent and children decide together and share a lifetime | A small composite may be one stream; test shared invariants and whether children live independently. |
| Independent instances appended together only for reporting | Give each its own identity; build the combined view from facts. |
| A named collection makes its own decisions | It may be a real entity: separate its membership facts from its members' histories. |
| Unrelated technical happenings share a source | An audit or observability log is not a domain decision boundary; split by business concern or leave to observability. |
| Groups of events with independent lifecycles (profile vs sessions) | Consider one identity each, then re-evaluate rules and references that cross the split. |
| A closed instance still needs its history | Retain the identity by default; different access frequency alone is no reason to split. |
| Archive custody has its own business lifecycle | Consider a linked identity for custody facts; preserve the original history. |

Length, age, event count, a conjunction in a description or a collection-like name each fail to
prove a boundary wrong: a thirty-year account is correctly one long stream. Report a defect only
with the lost business meaning, lifecycle independence or consistency that follows.

## Event meaning is a separate check
A correctly routed event can still be unclear. Do not name an event or command for a form:
`Update/Edit/Save/Set/Change/Manage<Noun>` and `<Noun>Updated/Changed/Edited/Saved/Modified` are
not accepted names. Name the business act, or for a correction say what it corrects
(`ResultCorrected`); ask which decision happened and whether a consumer can tell it from other
changes without comparing snapshots. For naming facts use `cratis-modeling-design-event-model`. Do not split every property into an event, and do not merge recognized facts
because one command produced them. Separately, an event whose payload restates the creation event is a review signal (major only when
meaning is lost, a rule is bypassed or consumers become ambiguous); historical generations are
exempt from that signal, not from the naming rule.

## Contrasting examples
- A research study may accumulate observations for years; duration does not invalidate the study
  identity, yet participants or lab analyses may have their own lifecycles.
- A diagnostic panel request may own several measurements finalized together; a measurement that
  can be commissioned and repeated alone suggests its own identity and a rule joining results.
- "All analyses received today" is a query; a scheduled analysis batch with its own authorization,
  capacity and completion decisions can be a real instance.
- Closing a study needs no rewrite into an ArchivedStudy stream; a separately managed legal-custody
  case may warrant a linked identity.

## Boundary decision tree
Work top to bottom for each stream; stop at the first answer that applies.

```text
Does the stream have a natural business identity (one booking, one invoice, one member)?
 no  -> it is a collection or a log: keep facts on the real instances, build a read model
 yes -> does every event in it belong to that one instance's own lifecycle?
         yes -> boundary is right, however long the history gets
         no  -> the boundary is too wide: split by the instance each event is about, then
                re-check every rule and reference that crossed the split
```

## Red flags that the boundary, not the volume, is wrong
Each is a signal that needs the lost business meaning named before it is a finding:
- events with no shared business meaning (a technical log, `SystemMetricRecorded`): use an
  observability system or a view, not a domain stream;
- one stream holds several unrelated instances (every member's events under one constant id);
- nobody can say which single business question the stream answers, or the answer is a list
  of unrelated questions: look for a collection or a log;
- a stream is appended to for a reporting need, not a business decision.

Do not use "no natural end" on its own as a red flag: an open membership has none and is still
one identity.

## Boundary patterns by domain
Each entry names the identity and the question that tests it. Durations are not part of the
test; they vary by business.

| Domain | Identity (one stream per) | Test question | Counterexample to watch for |
|---|---|---|---|
| Invoicing | invoice | Is every event a fact about this invoice (issued, line added, paid, credited)? | an "all invoices of the month" stream: that is a query |
| Invoicing | payment attempt | Can a payment be attempted, refused and retried independently of the invoice's other decisions? | folding attempts into the invoice makes retries race the issuing decisions |
| Marina | berth booking | Does the booking have one owner (vessel) and a natural end (departure, cancellation)? | a berth stream that holds the whole stay history (billing, vessel changes): keep the booking's own history on the booking |
| Marina | berth (as a managed resource) | Does the berth itself make decisions (closed for repair, re-priced) or must occupancy be decided atomically (one vessel at a time)? | none for reserve and release facts: they may belong on the berth when it is the authoritative decision point (`consistency-and-concurrency.md` section 3); carry the booking id as a reference and keep the booking's own history on the booking |
| Memberships | membership | Is it one lifecycle (joined, renewed, lapsed, ended)? A thirty-year membership is still one stream | profile, preferences and login history bundled: three concerns with different decisions; split when they have independent lifecycles |
| Memberships | "all members" | none: it is a collection | model as a view |
| Course enrollment | enrollment | One member in one course, from enrollment to completion or withdrawal | a "course" stream that also carries every member's progress |
| Hire | hire agreement | From reservation to return, one customer and one item | an "active hires" stream beside a "completed hires" stream: lifecycle stages of one instance, not two identities |

A composite can be one stream when parent and children are decided together under shared
invariants (an invoice and its lines: lines are added and removed under invoice-wide totals and
status rules). Examine those shared invariants first. Split a child only when it has its own
business identity, its own decision authority and its own lifecycle, not merely because it is
created, changed or removed separately: then the child is an identity and the parent holds a
reference.

## Core rules that bear on stream design
- **Facts are immutable; a correction is a new event.** Never design a stream that needs an
  edit of history to be right (`consistency-and-concurrency.md` section 9).
- **No calculated events.** An event whose value is recomputed as source data changes (a running
  total, an average, "seats left") is a read model, not a fact. The exception is a calculation
  the business itself recorded at a point in time (the price quoted, an assessment): that is
  a fact, and later recomputation must not rewrite it.
- **Every command has an explained business origin.** A human action, a reaction to any
  modeled event, or a clock or application trigger can invoke a command; an external capture
  starts a process by appending facts, and any later command is reached through a reaction. Name
  the origin; do not infer a missing slice merely because no prior event exists. An origin
  nobody can explain (a command no persona or reaction issues) is the finding.
- **Open question versus decided failure.** An unanswered ownership or consistency choice is
  an open question: keep it visible in `STATE.md` with an owner. A rejection whose behavior is
  decided (the second claim is refused with a fixed message) is specified behavior: write it
  as a `then error` specification, not as a lingering note that makes it look unresolved.
- **Fan-out is a signal.** One command producing more than two events may be doing more than
  one job, or may be one outcome that always happens together. Check whether the facts can
  occur independently before reporting it; the business may recognize all of them.
- **Offline first.** Model how the work would run with people and paper before streams: a
  step that exists only because of the system (cache refresh, session check) is not a fact
  and needs no stream.

## Growth and snapshots
Design first, snapshot second. If a stream seems too long, first ask whether the identity is wrong
(split by the narrower business instance), whether events are too fine-grained, and whether
decisions read from a projection rather than replaying history. Snapshotting, caching and replay
speed are target concerns: Screenplay does not model them, and the model must never grow a stream
or an event only to make replay cheaper. Estimate before worrying: events per instance per year
times the instance lifetime. Measure real replay latency in the target before adding any snapshot
mechanism, and name the commands that actually replay the stream rather than read a view. A
thirty-year account is correctly one long stream; an eternal "all orders" stream is not.

## Short lifecycles
When the business has natural ends (a period, an attempt, a case, a booking), a stream per
end-bounded thing keeps streams short, keeps evolution cheap (old shapes stop being written
soon), and narrows races. Do not invent artificial periods where the business has none.

## Consistency questions per stream
Ask for each stream:
1. Which rules must hold *at the moment of appending* to this stream? (enforce here)
2. Which rules span several streams? (constraint, or recorded state-dependent rule)
3. Who else writes to this stream, and can they race? (concurrency scenario)
4. What does a retry of each command do? (retry identity, `unique event`)
5. Which views read it, and what may they show late? (projection lag)

## Constraint scope and what it implies for stream choice
- A Screenplay constraint covers the whole event sequence across all sources; narrower scope
  (per source type or stream) cannot be declared yet.
- `unique <prop> on <Event>`: the value belongs to one source; that source may re-claim it,
  and a new value from the same source frees the old one. Nulls are skipped.
- Constraint names are application-wide. Name an event property directly, not a nested path; do not mix event and property rules under one name. `ignore casing` applies only to property rules.
- `unique event <Event>`: at most once per source. Several `unique event` lines under one
  name are mutually exclusive until `released by`. This is how simple lifecycle rules
  ("one result per attempt", "withdraw once") can be enforced atomically today.
- So: if a rule is "one per X", make X's stream the source and use `unique event`; if it is
  "no two Xs share Y", put Y on the event and use `unique Y on`.

## Decision-scoped consistency (note)
Some event stores decide consistency by a query over tagged events instead of one stream
(often called dynamic consistency boundaries). Screenplay's authored `concurrency` scopes
can describe a check by event type, source type or stream, but the `concurrency` block
fails executable binding (`PLAY0271`). Routes can bind independently and do not protect
view reads. Model the stream by business identity; record unexpressible cross-stream rules
in the [invariant table](consistency-and-concurrency.md) rather than inventing a construct.

Complete compiled example: `streams-example.md`.

## Optional event data

An optional property may hide two situations. If the business names the absent case differently (the member declined, the date was never known versus not yet known), model a separately occurring fact as its own event. If it is an ordinary detail that is simply sometimes unknown, keep it optional and have the domain owner justify that in the event's `documentation`.

A `null` in a command or event specification value is refused with `PLAY0350`: in Chronicle an optional fact is a separate event. Record it with `produces when <property> != null` (ESM v88). Optional read-model values may be `null`, so do not add another event for every nullable view field.

Stage refuses a command whose produced event has an optional property (`STAGE-ESM-005`). To render an optional text such as a checkout note, give it its own event and make the command input required but possibly empty:

```play excerpt
command CheckOut
  id   AssetId identifier
  note Note
  produces CheckedOut
    for id
  produces when note != ""
    NoteRecorded
      for id
      note = note
```

`produces when note != null` on an optional input does not bind (`PLAY0268`), so a type without an empty value, such as a date, needs a separate command or a required choice the user makes. Ask the owner which one the business means; do not invent a placeholder date.

## Interview and review questions

Ask one missing question at a time. Without the owner, record the question, owner and a conservative option in `STATE.md`. Assume only when authorized, label it `ASSUMED` in `documentation` and `STATE.md`, and never change an identity on an assumption without approval.

1. **Instance** — what real-world thing is this history about, and when does it start and end? Two lifecycles joined by "and" mean two identities.
2. **Competition** — can two people do this at once, and what must never happen then? Classify each answer as a uniqueness, count or state rule.
3. **Retry** — if the reply is lost and the request is repeated, what should the second request see? Is the identifier chosen before the first attempt?
4. **Ownership** — who decides and operates these rules, which external systems take part, and what delay or disagreement is tolerated (see [boundaries](boundaries.md))?
5. **Growth** — how many events per instance per year, over how many years, and which commands read the history rather than a view? See Growth and snapshots above.
6. **Change** — has this event ever been stored in a running system? If so, the edit is contract evolution.

When reviewing, report only findings with a domain consequence:

- What single question does each history answer, and does it grow for the right reason?
- Is a history really a collection or a log with an instance's name?
- Does an optional property cover two situations the business names differently?
- Does another module depend on an event treated as internal?
- Could a calculated value matter historically (a price, an assessment)? Then it may be a fact.
- Is "eventually consistent" a business choice, or a gap nobody examined?
