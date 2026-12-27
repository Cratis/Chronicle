<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/commands.md -->
# Commands

## Contents

- Members
- Properties and the identifier
- Reading state before deciding
- Validation
- Conditions and clock operands
- Authorization
- Productions
- Mapping sources
- Responses
- Concurrency
- Handler
- Execution order and outcomes

Names in the examples are illustrative.

## Members

A `command` lives in a `StateChange` slice. A slice may hold several commands when they are the same decision seen from different callers; otherwise one command per slice.

| Member | Purpose |
| --- | --- |
| property lines | The caller's input. |
| `reads <ReadModel> …` | State the decision consults. |
| `available …` | Whether the command is offered at all; see the `cratis-screenplay-availability` (profile `cratis/screenplay`) skill. |
| `authorize <policy expression>` | Who may call it. |
| `validate` | Property rules and whole-command `require` conditions. |
| `produces …` | The facts recorded on acceptance. |
| `returns …` | The response. |
| `concurrency` | The scope checked when the events are appended. |
| `stream …` | The stream the events are appended to; see the `cratis-screenplay-streams-and-consistency` (profile `cratis/screenplay`) skill. |
| `calendar …` | The time zone `today` and `now` are read in. |
| `handler` | Computes whole event payloads, or chooses from a declared set of possible events. |
| `description`, `documentation`, `file` | Text and navigation. |

## Properties and the identifier

```play excerpt
command IssuePermit
  id    PermitId generated identifier
  plate PlateNumber
  zone  ZoneCode
  note  String optional
  tags  String[]
```

- `identifier` marks the one property that names the event source the command acts on. It is required and scalar.
- `generated` means the system creates the value from the concept's generation strategy; the caller cannot supply it. Use `generated identifier` when the command creates a new thing.
- Modifier order is `Type optional generated identifier`; a generated or identifier property cannot be optional.
- Use concepts and `type` shapes rather than bare primitives.

In a command body, `approve by <word>` with `optional`, `identifier`, `generated`, `subject` or `key` as the word parses as a property only if the model declares a concept or type named `by`. Otherwise it is an approval clause. Use `@approve` to force property parsing; normal property checks still apply (`subject` and `key` are not valid command modifiers). An approval clause is syntax only: executable binding refuses it (`PLAY1256`).

## Reading state before deciding

`reads` draws the read-model-to-command arrow: the view the command consults.

| Form | Meaning |
| --- | --- |
| `reads Desk` | Looks the view up by the command's identifier (requires the `command reads protected` preamble). |
| `reads Desk by deskId` | Looks it up by a named command property. |
| `reads Account as source by sourceId` | Aliased read. Every read of the same view needs an alias once there are two. The alias starts with a lowercase letter or an underscore; otherwise the line is refused with `PLAY0175`. |
| `reads ResourceMonth as totals` followed by an indented `by` block of `part = source` lines | Composite key: every key part mapped once from a required scalar command property. |

Refer to the state as `<alias>.<property>` or, for an unaliased read, `<ReadModel>.<property>`, in `require` conditions and in production mappings. A `produces when` condition cannot use it; it tests only command properties (also [whether an optional one was supplied](#record-a-fact-only-when-an-optional-input-was-supplied)), literals, enum members and clock operands. The Cratis target refuses an enum operand there (`STAGE-ESM-006`, with a message about destinations and mappings) but accepts one in `require`. When each member records a different fact, use a command per outcome, such as `CloseDealAsWon` and `CloseDealAsLost`.

Declare the application-root `command reads protected` preamble whenever a command decides from a read. With it, the decision is guarded against the view changing between the read and the append, a missing instance rejects with `<ReadModel> does not exist.`, and read paths may feed event mappings. Without it, a read-fed decision is authoring intent only and executable binding refuses it.

A view a command reads has exactly one admitted shape, because the guard watches the one history the view is keyed by:

- Every instance is routed by event-source identity: the view has one `key` property filled from `$eventSourceId`, and no `from` or `remove with` carries a payload `key`.
- The command looks it up by one required, non-generated scalar command property of type `String`, `Uuid` or a non-enum concept backed by either. Its type must match the view's key. An unsupported or incompatible key is refused with `PLAY0781`. The message names the refusal reason keyword and states the documented fix next to it, so read the message before looking up the reason table.
- For the Cratis target its key property is named `id`. Any other name compiles and passes `screenplay specs`, but Stage refuses the command (`STAGE-ESM-044`) because Chronicle finds a decision view's key only under that name. Rename the key with every query argument, specification and sample row that uses it, or give the decision its own view keyed `id`.
- A screen that also needs joined or nested data gets a second read model over the same events. Keep the decision view plain, and point the query at the second one.
- It handles a finite, non-empty set of events, each named in an explicit `from <Event>`.
- It declares removal: `remove with <Event>`. If nobody has said the thing can be removed, that is a question for the owner; do not invent a delete command to satisfy the check.

Never key such a view by a payload property (`from <Event> key <property>`), not even when the payload value happens to equal the identity the command addresses. A payload key, a join, a reducer with a `from` filter or more than one builder, `children`, `every`/`all`, a composite, generated, optional or collection key, a named source or stream outside a stream read (below), a singleton view or a missing `remove with` is refused (`PLAY0781`, error, with the reason). There is no advisory or unguarded fallback. When the rule needs facts from another history, do not bend the view. Record a fact on the source that owns the count and build the view from it (one command can produce a fact on each source with `for`; see "Limit a count across event sources" in `cratis-screenplay-streams-and-consistency`, `references/consistency-and-concurrency.md`), move the decision to the history that owns the state, give each scarce thing its own identity and claim it with a uniqueness constraint, or accept and compensate with the business's agreement. The `cratis-screenplay-streams-and-consistency` (profile `cratis/screenplay`) skill owns the refusal reasons and these alternatives.

For state that exists only so that commands can decide, declare the read model `passive` on its own line inside the declaration.

ESM v75 admits two more shapes under the same preamble. Read one stream by nesting `stream <Source>.<Stream>` and `streamId = <input or literal>` (or a `streamId` block of `<part> = <source>` lines) under `reads`. A read model folded from one stream declares `stream <Source>.<Stream>` without an id; it is then passive and every command read of it must name the same stream. A view built by exactly one reducer without a `from` filter is read by key. Stream-scoped reducers, `from` filters and all-streams reads are refused (`PLAY0781` reasons `stream-reducer`, `reducer-filters`, `all-streams`). Reasons, examples and the decision status are in `cratis-screenplay-streams-and-consistency` (profile `cratis/screenplay`; `references/stream-and-reducer-reads.md`). Decision 0195 was still marked proposed in Screenplay `main` when this was written; the implementation is in `main`.

### Name the refusal of a missing read

A protected read that finds no state rejects with `Validation` and `<ReadModel> does not exist.` Name the refusal with `message` on the `reads` line, either literal text or a `$strings.<key>` reference (localized):

```play excerpt
command RenameProject
  id ProjectId identifier
  reads ProjectView message "No such project"
```

The text replaces only that default message; the order of checks is unchanged. An empty, unquoted or non-`$strings` message is `PLAY1191`. A message on a reaction or policy `reads`, or on a command read outside `command reads protected`, is `PLAY1192`, because no refusal could show it. A `$strings` key no catalog defines follows `PLAY0357`.


## Validation

```play excerpt
validate
  plate not empty                  message "A plate is required"
  fee >= 0                         message "A fee cannot be negative"
  kind != visitor severity warning message "Visitor permits need approval"
  require fee >= Permit.fee
    message "An extension cannot cost less than the current permit"
```

Property rule: `<property path> <operator> [severity <level>] [message "<text>" | message $strings.<key>]`.

| Operator | Applies to | Meaning |
| --- | --- | --- |
| `not empty` | any | A value is present and not blank: text with a non-whitespace character, or a non-empty collection. |
| `max <n>`, `min <n>` | text, numbers | Length bound on text, value bound on numbers. |
| `> >= < <= == !=` `<value>` | scalars | Comparison with a literal, an enum member, `today` or `now`. |
| `length == <n>` | text | Exact length. |
| `decimals <= <n>` | `Decimal` | At most `n` decimal places (0–28). |
| `contains`, `not contains`, `starts with`, `ends with` `"<text>"` | text | Literal, case-sensitive text test. |
| `matches email` | text | Built-in, deliberately conservative email shape: no whitespace, exactly one `@`, a non-empty local part, and a domain of two or more non-empty dot-separated labels. Not full RFC address validation. The only named pattern. |
| `matches "<regex>"` | text | Portable regular expression; matches any substring unless anchored with `^` and `$`. |
| `all > <value>`, `all >= <value>` | a path through a collection | Every element satisfies the comparison: `lines.quantity all > 0`. |
| `rule <Name>` | any | A named predicate implemented in code. The name is a reference, not a declaration. |

`==` and `!=` take a literal on text, enum members, numbers and booleans; `>`, `>=`, `<` and `<=` apply to numbers, dates and date-times.

`require <condition>` states a rule about the command as a whole, typically over state it reads. Its `message` and `severity` go on indented lines beneath it. Write a rule that applies only sometimes as an implication: `require isExtension == false or newEndDate > endDate`.

Rules that matter:

- Every failed rule rejects the command, whatever its severity. Severity (`information`, `warning`, `error`; default `error`) only tells the caller how to present it.
- A rule that belongs to the value everywhere goes on the concept, not on each command.
- An absent optional value passes every rule except `not empty`.
- A named `rule` may carry one `file` or fenced block beneath it, or an `implementation` block with `hint` lines and later one body. A hints-only implementation, or a bare `rule <Name>` with neither, fails executable binding.
- A `validate` block may also contain one `file` or fenced block for a whole-command rule that cannot be declared.
- Rules and policies cannot refer to a `generated` property; the value does not exist yet.

## Conditions and clock operands

One condition grammar serves `require`, `produces when`, policy `require` and reaction `where`.

A command `require` (and `produces when`) may add and subtract on the left of a comparison, with spaces around `+` and `-`:

```play excerpt
validate
  require paidAmount + creditAmount <= total
    message "Payment and credit exceed the total"
```

- Terms are required scalar `Int` or `Decimal` command properties or numeric literals; a `Decimal` term widens the result. Only `+` and `-`, evaluated left to right; parentheses group comparisons, never terms.
- The right side is one literal or one property of the result's numeric type. Arithmetic on the right is refused. Text operators and clock operands do not mix with arithmetic.
- A protected read value (`balance.outstanding - amount >= 0`) is a term in `require` only, never in `produces when`. A missing value or an out-of-range result rejects the command as a Contract failure, not a failed rule.

- Comparisons: `==`, `!=`, `>`, `>=`, `<`, `<=`, `contains`, `starts with`.
- Combine with `and`, `or` and parentheses; `and` binds tighter than `or`.
- Operands: required properties, literals, enum members and clock operands. An optional property is admitted only in the `null` test of `produces when` [below](#record-a-fact-only-when-an-optional-input-was-supplied). A read path (`<alias>.<property>`) is admitted in two places only:
  - A command `require` under `command reads protected`, on either side of a comparison of numbers, text, enum members or booleans, or of `==`/`!=` between required scalar Uuid values (two concepts must be the same concept; a bare `Uuid` matches any Uuid concept). A `Date` or `DateTime` read path is refused, also against a clock operand; compare dates through command properties.
  - A policy `require` through the policy's own `reads`, on the left only, compared with a constant or an enum member. `$identity.id` and `$identity.userName` (ESM v87) are admitted only on the right of `==` or `!=`, against a required text property that is not an enum.

  A read path in `produces when` or a reaction `where` does not bind. `$env.<Name>` is also accepted, but a condition that uses it is authoring intent only and is refused at executable binding.

| Clock operand | Type | Notes |
| --- | --- | --- |
| `today` | Date | Offsets in whole days: `today + 30 days`, `today - 7 days`. |
| `now` | DateTime | Offsets in `hours` or `minutes`: `now + 2 hours`, `now - 30 minutes`. |
| `date of <path>` | Date | The calendar date of an instant, for example `date of now`. |

An offset amount may be a required scalar `Int` or `Decimal` command property: `now + minimumNotice minutes`, `today - graceDays days`. A protected read value works only inside `require`: `now + Terms.noticeHours hours`. The author writes the sign; a missing, null, negative or out-of-range amount rejects the command as a Contract failure. `today` counts whole calendar days (a `Decimal` amount must be whole); `now` accepts fractions. Event mappings and query tones keep literal amounts only.

```play excerpt
validate
  require startsAt >= now + minimumNotice minutes
    message "The appointment is too soon."
```

Pin both sides of the boundary: with `given clock "2026-03-10T12:00:00Z"` and `minimumNotice = 30`, `startsAt` at 12:30:00Z passes and 12:29:59Z is refused. A runtime without support refuses the whole document.

Clock operands are admitted in command `require` conditions, `produces when`, and as the right operand of a property rule on a `Date` or `DateTime` property, never with a [`Time`](concepts-and-generated-values.md#time-of-day). They are read in the command's calendar:

- `calendar "<IANA id>"` fixes the zone for this command.
- `calendar from $context.<member>` reads a member of the application `context` block .
- Without `calendar`, the application `time zone` applies; without that, UTC. The machine's zone is never used.

A specification fixes the clock with `given clock` and the zone with `given time zone`.

## Authorization

`authorize <policy expression>` names declared policies combined with `and`, `or` and parentheses. Repeated `authorize` lines combine with `and`. A gate on a module or feature applies to everything inside it and the command's own gate is added to it. A failed gate rejects before validation and produces nothing. Policies are declared at the application root with `policy <Name>` and one `require` line.

## Productions

| Form | Use when |
| --- | --- |
| `produces <Event>` with a mapping block | The default. The event is declared separately in the slice. |
| `produces event <Name>` with typed mappings | The event has no other producer; this declares it inline and appends to the command's identifier. |
| `produces when <condition>` with the event and its block indented beneath | The fact is recorded only when the condition holds. Several conditional productions are evaluated independently; when none holds the command is accepted and records nothing. |
| `produces operation <Name>` | The command performs declared external work; see the `cratis-screenplay-model-automation` (profile `cratis/screenplay`) skill. |

```play excerpt
produces PermitIssued
  for id
  tag permits
  plate      = plate
  validUntil = validity.until
  issuedBy   = $identity.name

produces when until > today + 180 days
  LongExtensionGranted
    for id
    until = until

produces event PermitExtended
  until Date = until
```

### Record a fact only when an optional input was supplied

From ESM v88 (the target must admit v88), `produces when` can compare an optional command property with `null`. Use it instead of making the input required or inventing an empty value:

```play excerpt
command CheckOutAsset
  assetId String identifier
  note    String optional
  produces when note != null
    NoteRecorded
      for assetId
      note = note
```

- `note != null` holds when the caller supplied the value, `note == null` when they left it out. `""` and an empty list count as supplied.
- The left side is a direct optional property of the command, of any type. A required property, a nested path and `require` are refused (`PLAY0268`).
- Under `note != null`, a direct mapping in that production may fill a required event property. `and` keeps that; `or` and `== null` do not, and the mapping reports `PLAY0273`.
- The value itself still cannot be compared: `note != null and note == "x"` is refused.
- Specify both outcomes: one specification that supplies the input, and one that leaves its line out.

Lines inside a production:

- `for <property>` names the command property that is the event source for this event. State it on every plain `produces`; an omission with an available identifier reports information `PLAY0478`. Different productions of one command may target different event sources.
- `stream <Name>` and `tag <value>` set the stream and add tags for this append only.
- `<eventProperty> = <source>` maps a value. Without a handler, map every required property; an unmapped optional property is absent. The Cratis target refuses an event with an optional property (`STAGE-ESM-005`); give the value its own event instead; see the stream patterns of the `cratis-screenplay-streams-and-consistency` (profile `cratis/screenplay`) skill. Nothing is copied by name. A fixed-output handler supplies the whole payload, not just unmapped properties.
- A source can be a dotted path into a composite property or a protected read.

Several unconditional productions are appended in the written order, all or nothing.

A command cannot produce a `public` event; publish through an outbound `Translate` slice.

## Mapping sources

| Source | Value | Binds executably |
| --- | --- | --- |
| `<property>` | A direct command property. | Yes |
| `<property>.<member>` | A nested input member. | Do not assume executable support; check binding. |
| `<alias>.<property>` | A property of a protected read. | Yes, with `command reads protected` |
| `"text"`, `0`, `true` | A literal. | Yes |
| `$context.occurred` | When the command was received. | Yes |
| `$context.causedBy.subject`, `.name`, `.userName` | The identity recorded as the cause. | Yes; the Cratis target refuses it |
| `$identity.id`, `.name`, `.userName` | The caller. Same values as `$context.identity.…`. | Yes; the Cratis target refuses it |
| `$identity.<detail>` | A scalar detail declared in the `identity` block (ESM v81). Absent for an anonymous caller or a missing claim: an optional property stays absent, a required one rejects. See [context and identity](context-and-identity.md). | Claim details; code and `file` details are unsupported |
| `$identity.isAuthenticated`, `$identity.roles` | Whether the caller is signed in, and the caller's roles. | No |
| `$identity.claims.<name>` | A claim value. | No |
| `$context.tenant` | The tenant identifier. | No |
| `$context.causation.type` | What kind of cause started the command. | No |
| `$context.<provided name>` | A value declared with `provide`. | No |
| `$env.<NAME>` | An environment value. | No |

A source marked "No" compiles and documents intent, but executable binding refuses the model with `PLAY0268`. When a slice must reach an executable verdict, use a verified host binding for trusted context. Never let the caller supply its own tenant, claims or audit identity.

"Yes" is the binding verdict, not target support. The Cratis renderer captures only `$context.occurred` at the command boundary and refuses the caller and cause rows with `STAGE-ESM-013`, although `screenplay specs` passes. To record who acted in a rendered application, declare an identity detail from the token claim that carries the identifier and map `$identity.<detail>`. Run target admission with the `cratis` version you will render with: one that bundles an older renderer refuses the detail with `STAGE-ESM-016`. Do not work around a refusal by adding the caller as a command input.

Mappings copy values; they do not calculate, with one exception: a clock expression (`today ± N days`, `now ± N hours|minutes`, `date of now`) can be the source, so a derived value need not be caller-supplied. It is evaluated in the command's calendar, then the application time zone, then UTC. `now ± N days` is 24 hours elapsed. A reaction-invoked command reads the triggering event's occurrence instant. An optional `Date?` target is accepted. A wrong target type reports `PLAY1181`; `date of` anything but `now` reports `PLAY0268`. The mapping is not a caller-overridable default: the caller cannot replace it. Other arithmetic belongs in a `handler` body or in the projection that reads the events. A mapping source or condition with `&&`, `||` or a call such as `Math.max(a, b)` outside inline code warns `PLAY1220` (an error later); rewrite it as a Screenplay condition or move it into a `rule` or inline code block.

```play excerpt
produces InvoiceIssued
  for id
  dueDate  = today + 14 days
  issuedAt = now
  issuedOn = date of now
```

## Responses

- `returns <property>` returns one scalar command property, typically the generated identifier.
- A bare `returns` followed by `<name> = <property>` lines returns a record. A field may state its type: `receiptId ReceiptId = receiptId`.

Declare at most one response, as a sibling of the productions. A response repeats command values; it cannot return a read model or a computed value. A caller that needs the resulting state subscribes to an observable query.

## Concurrency

```play excerpt
concurrency
  eventSource
  events PermitIssued, PermitRevoked
```

| Dimension | Scope of the check |
| --- | --- |
| `eventSource` | The command's event source id. |
| `sourceType <Name>` | An event source type. |
| `streamType <Name>` | A stream type. |
| `streamId <Name>` | A stream id. |
| `events <Event>[, …]` | Only these event types. |

The executable model does not bind this block: it records the intended scope, and the event store's default optimistic check is what applies at append. A command with `reads` cannot also declare it (`PLAY0783`). Each dimension appears at most once and the block needs at least one. The loser of a race is rejected with a concurrency outcome and may retry.

## Handler

Prefer plain `produces` when mappings can express the payload. When code is needed, first declare the output contract and record the pending work:

```play excerpt
command ExtendPermit
  permitId  PermitId identifier
  extraDays Int
  handler
    implementation
      hint "Calculate the new expiry using the agreed operating calendar"
  produces PermitExtended
    for permitId
```

**Binding.** A bodyless `implementation` binds to a pending requirement (`PLAY0695`, information), with optional ordered nonblank quoted `hint` lines. It is not evidence of implementation. Use just one handler across composed fragments (`PLAY0698` for another beside a pending handler). Pending fixed output without a production (`PLAY0696`) or with a conditional production (`PLAY0697`) does not bind. Replace the pending intent with one nonempty, language-tagged body (a `file` resolved by the compiler or a fence); the `implementation` wrapper may keep the hints alongside the attachment. An unresolved or empty attached body, or an attached handler with neither unconditional `produces` nor `may produce`, is refused (`PLAY0800`).

**Fixed output.** With unconditional `produces`, return one complete payload per line in order. The model owns event types, cardinality, destinations, stream routing and tags. The body owns every payload value; reference execution with a provider does not merge body values with mappings. Keep authorization, validation and state-dependent `require` decisions declarative.

**Variable output.** Put `may produce` first in `handler` instead of `produces`. List each allowed event identity once, with a destination and optional `stream` and `tag` lines. `for <property>` selects a required scalar command property (only the identifier may be generated). `for one of <collection>` requires a non-generated required collection and the body must return a destination in that collection. Omit `for` only with exactly one identifier. A provider can return an empty batch, reorder events or repeat an allowed event, supplying whole payloads. It cannot return an undeclared event or choose a destination outside the declared rule (`PLAY0822`/`PLAY0823` for invalid declarations). Use pending `implementation` here too when the body is not ready.

**Execution and Stage admission.** Validate the model root with `screenplay <folder> --warnaserror`; run `screenplay specs <folder>` separately. The standalone runner can prove refusals that occur before the body; reaching the body is Unsupported (`ImplementationBody`), with no append, not a passing spec. The Cratis renderer turns a described or foreign-language handler into one that throws and marks the plan `Degraded` (`STAGE-DEGRADE-002`, `STAGE-DEGRADE-003`); it refuses the plan under strict mode or when a reaction invokes the command. The Stage sandbox and its spec runner execute an attached C# body, inline or from a file, when every `produces` is unconditional; they still refuse `may produce` handlers, which only the renderer accepts. Conditional productions beside a handler are refused. Keep the body pure, because one request can run it more than once. Stage still checks declarative destinations and restrictions on any supplied mappings (for example, unsupported occurrence sources), even though the handler supplies the payload. Do not assume reference binding proves Stage admission. For body APIs and target checks use the target skill, such as `cratis-stage-render-slice` (profile `cratis/stage`).

## Execution order and outcomes

A command is evaluated in this order: authorization, property rules, required reads, provided values, `require` conditions, then productions and the response. The first failing stage decides the outcome:

| Outcome | Cause |
| --- | --- |
| Unauthorized | An `authorize` gate failed. |
| Validation | A rule or `require` failed, or a required read found no instance. |
| Constraint | A `constraint` refused one of the events; none are committed. |
| Contract | A stream route or stream id could not be formed from the command's values. Nothing is appended and no response is returned. |
| Concurrency | The concurrency scope changed since the decision was made. |
| Conflict | Under `command reads protected`, a fact relevant to a read was appended between deciding and committing. Nothing is committed; a constraint rejection takes precedence. |
| Accepted | All events committed together. |
