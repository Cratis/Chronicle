---
name: cratis-screenplay-specify-outcome
description: Use when writing, fixing or running Given/When/Then specifications in a Screenplay .play model (command success and refusal, read-model and query results, reactions, clocks, triggers, captures, abilities, graphs, state machines, workflows) with `screenplay specs`. Not for declaring the slice (use cratis-screenplay-declare-slice) or testing a running backend or rendered app (use cratis-specifications-exercise-backend or cratis-stage-run-sandbox).
compatibility: Requires the Screenplay CLI.
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/SKILL.md -->

# Specify outcomes in Screenplay

Skills named below are in profile `cratis/screenplay` (`cratis-screenplay-*`) or `cratis/application` (`cratis-specifications-*`).

## What a specification is

A `specification` names a concrete scenario in its slice, `statemachine` or `workflow`. `given` sets history, state, caller and clock. One `when` performs the action. `then` asserts new facts, read model or query state, a response, invocations or a refusal.

`screenplay specs` (or the read-only MCP `run-specifications` tool) binds the model to its executable semantic model and runs the selected executable specifications in memory. The default runner starts no Arc, Chronicle, database or network, and runs no attached code. A specification that calls a query implemented by a performer is omitted with informational `PLAY0270`; it does not appear as unsupported. Each selected scenario ends as one of:

- **passed**: every stated outcome matched.
- **failed**: differences show expected/actual values. `--verbose` (MCP `verbose: true`) adds snapshots and safe fixture details; `pii`/`secret` stay hidden.
- **unsupported**: the scenario reached something the evaluator cannot execute, such as an opaque body, a policy predicate or a generated value nobody pinned. It reports a capability and a reason. An unsupported scenario never counts as a pass, and it never satisfies `then error`.

Before writing or reviewing, read [scenario discipline](references/scenario-discipline.md).

A specification runs **only its own slice's** reactions, captures and outbound publications until no new facts remain. A command invoked in another slice is decided, and its refusal reaches `on refused`, but its events are not kept. Assert the handover with `then invokes`, not the other slice's events (`PLAY0285`).

## When to use it

Use it to verify a slice's command, read and automation contracts before implementation; use `cratis-specifications-exercise-backend` for real execution (including races, once-only external effects and elapsed time), or `cratis-stage-run-sandbox` for the rendered application.

## Default path: one success, one refusal, one view

First run `cratis screenplay guide` for success, refusal and view syntax; see [scenarios](references/scenarios.md) for detail. Start with a command with an identifier, rules and a produced event:

```play excerpt
command ScheduleWorkshop
  workshopId WorkshopId identifier
  title WorkshopTitle
  seats Int
  validate
    seats > 0 message "Seats must be positive"
  produces WorkshopScheduled
    for workshopId
    title = title
    seats = seats
```

1. If more than one specification uses the same input, declare a typed `example` of it at slice level, next to the specifications.
2. Write the accepted case. Put the action under `when`. Under `then <Event>`, state the destination with `for` and every required payload property.
3. Write one refusal for each rule the slice promises. Override only the offending input on the `when` line and expect `then error "<the rule's message>"`.
4. Add `given` facts only for state the decision reads.
5. For the view, `given` the events in order, then assert the read model or query ([view specs](references/view-specs.md)).
6. Run `screenplay specs <model folder>` and require exit code `0` **and** a `passed` result for every intended scenario and case. Zero selected specifications can exit `0`; neither that nor a missing result proves coverage. To run one scenario, add `--filter <Module>.<Feature>.<Slice>.<Specification>`. Add `--format json` to check `results` by address in automation.

```play excerpt
example Pottery : ScheduleWorkshop
  workshopId = "11111111-1111-4111-8111-111111111111"
  title = "Pottery basics"
  seats = 12

specification SchedulingPottery
  description "A valid request records one scheduled workshop"
  when Pottery
  then WorkshopScheduled
    for "11111111-1111-4111-8111-111111111111"
    title = "Pottery basics"
    seats = 12

specification RefusingNoSeats
  when Pottery seats = 0
  then error "Seats must be positive"
```

The view specification goes in the slice that declares the projection and query:

```play excerpt
specification CountingDownSeats
  given WorkshopScheduled
    for "11111111-1111-4111-8111-111111111111"
    title = "Pottery basics"
    seats = 12
  when append SeatBooked
    for "11111111-1111-4111-8111-111111111111"
    attendee = "Robin"
  then readmodel SeatsLeft
    id = "11111111-1111-4111-8111-111111111111"
    available = 11
  then query SeatsFor
    arguments
      id = "11111111-1111-4111-8111-111111111111"
    result
      available = 11
```

## Capability catalog

Every line belongs inside a `specification` unless it says otherwise. Value lines are indented under their step.

### Scenario structure

- `specification <Name>`: in a slice, addressed `<Module>.<Feature>.<Slice>.<Name>`; in a `statemachine` or `workflow`, `<Declaration>.<Name>`; a slice's graph specification, `<Slice>.<Name>`.
- `description "<text>"`, or a fenced `text` block: states the rule this scenario witnesses. It is report-only (`PLAY0270`).
- `file <path>`: the repository-relative file that realizes the specification.
- `example <Name> : <Command | Event | ReadModel>`: a named, possibly partial fixture holding property values, an optional `for` and optional `generated` values. Declare it at slice, feature, module or document level.
- Using an example: put its name where a type name would go in `given`, `given readmodel`, `when`, `when append`, `then` or `then readmodel`. One override can follow on the same line (`when Pottery seats = 0`); further overrides are indented. An override replaces the whole value. Examples cannot supply callers, clocks, query rows, responses, triggers or captures.
- `parameter <name> <Type>`: a typed case column; append `[]` to the type for a collection, or add `optional` to allow `null` but not an omitted assignment.
- `case <Name>`: one row, run as `<Specification>_<Case>`. Assign each column exactly once with a concrete value; the first assignment can follow the header inline.
- `case.<parameter>`: substitute a case column into a whole fixture or expectation value.

### Givens

- `given <Event | Example>` with `for <id>` and values: a fact that already happened.
- `given readmodel <ReadModel | Example>`: a complete instance, including its key, seeded directly.
- `given caller`: an explicit caller; use at most one fixture. An effective gate needs one (`PLAY0389`) unless it consists solely of one `anonymous` policy. Omitting it supplies no caller; an empty block supplies an unauthenticated caller. It does not set a reaction's actor.
- `authenticated` under `given caller`: mark the caller authenticated.
- `id "<id>"` under `given caller`: supply the caller identifier for a policy that compares the caller's identity.
- `role "<role>"` under `given caller`: add a role; repeat for more roles.
- `claim "<type>" = "<value>"` under `given caller`: add a claim; repeat for multiple values. A `groups` claim satisfies `require group`. `userName "<name>"` (ESM v83): see [view specs](references/view-specs.md).
- `given caller as <Persona>`: a caller synthesized to satisfy every policy of a declared persona. It has no body.
- `given identity` (ESM v85): audit values for `$identity.*` and `$context.causedBy.*`, never authorization; `PLAY1247`-`PLAY1251`. See [audit identity](references/audit-identity.md).
- `given clock "<instant>"`: the instant the scenario happens at, in ISO 8601 with `Z` or an offset (`PLAY0461` otherwise). Use it at most once. For a clock offset, a fixed query filter or a tone, pin one passing and one failing boundary.
- `given time zone "<IANA id>"`: the zone for calendar and `today` conditions and a query's `calendar from $context.<member>`. At most once.
- `given generated <Command>.<property> = <value>`: pins the next generated value for a command that a reaction invokes. Write one line per invocation, in order.
- `given <System>.<Ability> returns` (with fields), `answers <Outcome>` or `fails "<reason>"`: what an ability call answers while a reaction runs.
- `given capture <Capture>` with record fields: the record a non-event capture last saw for a key.
- `given graph <Graph>` with `has node <Label> <key>` and `has edge <TYPE> from <source> to <target> [identified by <value>]`: graph state that exists before the action.
- `given operation <Name> fails`, `then operation <Name>`, `then compensated <Name>`: parse, but no executable model admits them (`PLAY0268`); never use them for acceptance.

### Actions (at most one)

- `when <Command | Example>` with input values: issue the command.
  - For a `generated identifier`, `for "<id>"` supplies the value.
  - Otherwise `for` asserts the destination, and you set the identifier as an ordinary property.
  - `generated <property> = <value>` pins any other generated property.
- `when append <Event | Example>` with indented `for` and values: append one occurrence. This enforces constraints, projects the event and runs this slice's reactions.
- `when query <Query>` with argument lines: call a portable read-model query with its `by` and filter arguments. It must assert an outcome (`PLAY0465`).
  A text search filter takes `search = "…"`: see [text search outcomes](references/text-search.md).
- `when clock "<instant>"`: requires a strictly earlier `given clock`. Each `every` or `at` occurrence in `(given clock, when clock]` runs once at its due instant, in time order.
  For a query with a `tone <name>` block, a fixed clock `filter` or a `calendar`, see [tone outcomes](references/tone-outcomes.md).
- `when trigger <Trigger>` with values: an application trigger fires.
- `when capture <Capture>` with record fields: a non-event capture sees one record of its source.
- `when redelivered <Event> to <Reaction>`: delivers exactly one given occurrence to one reaction without appending it again. If several occurrences could match, narrow with `for`, values, `stream` or `no stream`.
- No `when` at all: checks established state with `then readmodel`, `then no readmodel` or `then query`, or a single query call with `then error`. Event outcomes need an action (`PLAY0352`).

### Event outcomes

- `then <Event | Example>` with `for` and required values: one expected new fact. State the complete count and order. After `when append`, omitting them skips this comparison; which facts stated ones cover is in Comparing outcomes in [scenarios](references/scenarios.md).
- `tag <value>` (repeatable) or `no tags` under a `then` event: the event's exact tags, or no tags at all. To set a payload property named `tag`, write `@tag`.
- `stream <Source>.<Stream>`: the route of an occurrence on `given`, `when append`, `then`, an event example or a redelivery locator.
  - A keyed stream takes `streamId = <literal>`. A composite stream takes a bare `streamId` block of part assignments.
  - `no stream` is allowed only on `then`, an event example or a locator (`PLAY0547`).
  - A `when <Command>` refuses both forms (`PLAY0548`).
- `then events in any order`: compare the facts as a set while keeping the count exact.
- `then no events`: the action succeeded and produced no new facts. It cannot sit beside event expectations, `then events in any order`, `then error` or `then denied` (`PLAY0545`).
- `then returns <value>`, or `then returns` with fields: the command's scalar response, or a subset of its record response.
- `then invokes <Command>` with values: an invocation made by this slice's reactions. Once you state one, every invocation must match in count and order (any order under `then events in any order`). Only the stated values are compared.
- `then invokes <System>.<Ability>` with inputs: an ability call.

### State and query outcomes

- `then readmodel <ReadModel | Example> [exactly]` with the key and values: projected state. For templates, assert the rendered string, not the template (see [view specs](references/view-specs.md)).
- `then no readmodel <ReadModel> for <key>`: no instance exists for that scalar key in the final state. It passes for a never-existing key, so to prove a removal, give the instance, run the removing action, then assert absence. See [absence assertions](references/absence-assertions.md).
- `then no readmodel <ReadModel> for` with an indented block of `<part> = <value>` assignments: no instance exists for that composite key; state every named part.
- `then query <Query> [exactly]` with an `arguments` block and repeated `result [exactly]` blocks: the rows a caller gets. No `result` (and no refusal) means zero rows. Use one comparison mode for all rows.
- `then query <GraphQuery> [exactly]`: assert rows against the graph snapshot, not a read-model query; collected properties take structured values.
- `then result [exactly]` (repeatable) or `then no result`: the rows of a `when query`.
- `then graph <Graph>` with `has node|edge`, `no node|edge`: graph state. Properties go only under `has`.

### Refusals

- `then error "<message>"`: rejected for this reason. Use `"$strings.<key>"` for a localized rule and `case.<parameter>` inside a table.
- `then error`: rejected for an unnamed non-authorization reason. Never write `then error ""`.
- `then denied`: authorization denial. For a query, write it after `when query`, or after a `then query` with arguments and no `result`.

### State machine and workflow outcomes

Write these inside the `statemachine` or `workflow`. The full process semantics are in `cratis-screenplay-model-automation`.

- `then is <State>`: the state the instance is in after the event.
- `then starts <Workflow>`: entering the state started the workflow. State every workflow started, in order.
- `then invokes <Command>` or `then invokes <System>.<Ability>`, without values: a command or ability the run invoked. State every invocation, in order.
- `outcome <Node> <outlet>`: the outlet a node takes: action `next|failed|refused`, wait `resumed|expired`, approval `approved|rejected|expired`, for-each `each|completed`, ability action its declared outcome outlets, `next` or `failed`, compute node its declared outlets.
  - Triggers, decisions and joins take no outcome. An unstated action takes `next`; an unstated wait or approval suspends the run. A `failed` action is invoked once per allowed attempt.
- `given <Event>` with indented `for` and values: replay process history.
- `when append <Event>` with indented `for` and values: drive a state machine, or start a workflow through a matching event or state entry trigger.
- `when start <key>` in a workflow: start it directly for the subject key when testing a manual or scheduled trigger (quote a text key).
- `then completes`, `then fails at <Node>`, `then waits at <Node>`: how the run ended.

### Values

- `<property> = <value>`: a concrete literal, object or list; expressions are not executable values. `null` is valid only for an optional read-model property (`PLAY0353`); a command or event value never takes `null`, because an optional fact is a separate event (`PLAY0350`).
- Structured values: write the property name on its own line, with the object's members indented beneath it. A list element is `item <value>`, or a bare `item` with an indented block. `<property> none` is an empty list, `<property> empty` an object without members, and a member named `item` is written `@item`. Screenplay has no JSON values (`PLAY0833`). Lists compare in order.

### Running

- `screenplay specs [path] [--filter <address>] [--format json]`: a folder is one application; a file runs with its imports only.
- `--filter` takes one exact, case-sensitive address or semantic id. A table address runs every case; `<Specification>_<Case>` one.
- Exit codes: `0` all selected passed (possibly zero); `1` at least one failed; `2` invalid input or selection; `3` the model did not bind, or nothing failed but something was unsupported.
- MCP `run-specifications`: use when working through a model workspace; with no selector it runs all executable specifications. Its selectors and paging are in [running through MCP](references/running-mcp.md).

## Off the default path

- **The decision reads state.** For a policy that `reads` a view, seed that view with a complete `given readmodel` (key included) beside the `given caller`; the view's own specifications prove its projection. For a command's own `reads`, replay the declared facts that build the view, or seed it when none builds it. Never invent events to build a view. See Stateful and authorized commands in [scenarios](references/scenarios.md).
- **The gate needs a caller.** Use `given caller as <Persona>` when a declared persona satisfies the policy. Otherwise write an explicit `given caller`. To exercise a denial, choose a caller the gate actually denies and assert `then denied`.
- **Only the values differ between scenarios.** Use a case table; see [named cases](references/named-cases.md).
- **An outcome comparison is unclear.** See Comparing outcomes in [scenarios](references/scenarios.md).
- **The view is built from another slice's events.** Use `when append <Event>` in the view's slice, with `for <id>` indented beneath it. A slice can append an event declared elsewhere.
- **The query is implemented by a performer.** Exercise it in a backend specification (`cratis-specifications-exercise-backend`); neither `when query` nor `then query` proves it in the reference runner.
- **The difference between a refused read and an empty answer matters.** See [query rejections](references/query-rejections.md).
- **Beyond a generated ID or scalar return.** See Generated values and responses in [scenarios](references/scenarios.md).
- **Automation reacts** to a fact, a trigger, the clock or an ability answer. See Reactions, triggers and clocks in [scenarios](references/scenarios.md).
- **A graph changes, a graph query returns rows or is denied.** See [graph steps](references/graph-steps.md).
- **A projection can see a child before its parent, or a command compares dates.** See [projection ordering and date boundaries](references/boundary-scenarios.md).
- **Routes or streams are part of the promise.** Use `stream` and `no stream` lines; the declarations are taught in `cratis-screenplay-streams-and-consistency`. Stream reads: `references/scenarios.md`.
- **Captures or translation slices:** `cratis-screenplay-model-translation`.
- **The runner reports unsupported.** Leave it unverified and cover it at the first executable boundary; never weaken the assertion. Embedding the evaluator for attached bodies is C#-only (see Host body execution in your language reference).
- **Finding cases:** ask the [case questions](references/case-questions.md).
- **Handing off:** [coverage worksheet](references/coverage-worksheet.md); business readers: [scenario narrative](references/scenario-narrative.md).

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp); only the project's languages are installed.

## Avoid

- Writing `then no events` for a refusal. It asserts a successful action.
- Leaving a slice specification without graph steps and without any `then`. It does not bind. In an ordinary slice specification, write `then no events` to assert that a successful action produced no new facts; after `when append`, it asserts only that no facts followed the appended event.
- Leaving a graph specification without `then graph` or a graph `then query`, the only outcomes it checks. A `given graph` step (not owning a graph or appending its input event) makes one, and it binds without a `then` but checks nothing.
- Inferring the destination from a payload field. Assert `for` on the expected event.
- Asserting another slice's events. Move that assertion to the owning slice, and use `then invokes` here.

## Related skills

- `cratis-screenplay-declare-slice`: what these scenarios exercise.
- `cratis-screenplay-model-automation`: reactions, state machines, workflows.

Read [provenance](references/provenance.md) when checking attribution.
