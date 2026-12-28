<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/scenarios.md -->
# Scenario patterns

## Contents

- Stateful and authorized commands
- Generated values and responses
- Reactions, triggers and clocks
- Abilities
- Comparing outcomes
- Reading a failed or unsupported result

Each pattern assumes the slice declares the events, views and personas it uses.

## Stateful and authorized commands

This pattern uses a command that reads a view and is guarded by a policy:

```play excerpt
command reads protected

policy CanBook
  require role "Attendee"

persona Attendee
  policy CanBook

command BookSeat
  workshopId WorkshopId identifier
  attendee String
  reads SeatsLeft as stock
  authorize CanBook
  validate
    require stock.available > 0
      message "The workshop is full"
  produces SeatBooked
    for workshopId
    attendee = attendee
```

Replay the facts that build the view, setting `for` to the view's key. Then give the caller:

```play excerpt
example RobinBooks : BookSeat
  workshopId = "11111111-1111-4111-8111-111111111111"
  attendee = "Robin"

specification RefusingAFullWorkshop
  given WorkshopScheduled
    for "11111111-1111-4111-8111-111111111111"
    title = "Pottery basics"
    seats = 1
  given SeatBooked
    for "11111111-1111-4111-8111-111111111111"
    attendee = "Sam"
  given caller as Attendee
  when RobinBooks
  then error "The workshop is full"

specification RefusingAnUnknownWorkshop
  given caller as Attendee
  when RobinBooks
  then error "SeatsLeft does not exist."

specification DenyingAGuest
  given caller
    authenticated
    role "Guest"
  when RobinBooks
  then denied
```

- The rule message goes on its own indented line under `require`.
- With `command reads protected`, a missing instance is refused with the message `<ReadModel> does not exist.`
- An empty `given caller` block supplies an unauthenticated caller. Omit the fixture for a gate consisting solely of one `anonymous` policy; other gates require a fixture.
- `id "<id>"` supplies the caller identifier. `claim "<type>" = "<value>"` lines add claims to an explicit caller.
- To see which caller `given caller as <Persona>` produces, call `declaration-details` with the persona's `address`, `kind: "Persona"` and `view: "caller"`. Inspect the synthesized caller and policy contributions, or the refusal if synthesis fails.
- A persona policy can exclude roles: with `require role "Clerk" and not role "Guest"`, the caller has only the role `Clerk`. An older compiler refuses every `not` with `PLAY0573`. The current one still refuses it in these cases, so write an explicit `given caller` there:
  - `not` covers something other than roles, such as `not claim`, `not group` or `not authenticated`, even in an `or` alternative that is not used
  - any policy of the persona reads state
  - the caller needs a role that a policy excludes; other `or` alternatives are not tried
- For a policy that `reads` a view, seed the view with `given readmodel <Example>` beside the `given caller`: the scenario proves the authorization decision, not how the view is built. For a command's own `reads`, replay the declared facts as above, or seed the view when no declared fact builds it. Never invent events to build a view. A seeded example must be complete, including its key. A seeded view does not prove the projection, so replay the building facts in the view's own specification.

### Reads of one stream or a reducer (ESM v75)

When the command's `reads` names `stream <Source>.<Stream>` (see `cratis-screenplay-streams-and-consistency` (profile `cratis/screenplay`), `references/stream-and-reducer-reads.md`), the evaluator reads and guards only that stream and key.

- Route each `given` fact that builds the view with the same `stream <Source>.<Stream>` and `streamId = <literal>`. A fact on another stream does not reach the read; add one as a negative case only when that isolation is the promise.
- A view built by an unfiltered reducer is read by key; a fact of a handled type conflicts whichever stream carried it.
- No specification step stages a competing write between deciding and committing, so a stream or reducer conflict is not provable here. Cover it with `cratis-specifications-exercise-backend` (profile `cratis/application`).

## Generated values and responses

Pin every generated value the scenario reaches. On `when`, `for` supplies a `generated identifier`. `generated <property> = <value>` pins any other generated property. `then returns` checks the response:

```play excerpt
command PlaceOrder
  orderId OrderId generated identifier
  dish String
  produces OrderPlaced
    for orderId
    tag kitchen
    dish = dish
  produces DishQueued
    for orderId
    dish = dish
  returns orderId

specification PlacingASoup
  when PlaceOrder
    for "11111111-1111-4111-8111-111111111111"
    dish = "Soup"
  then events in any order
  then DishQueued
    for "11111111-1111-4111-8111-111111111111"
    dish = "Soup"
  then OrderPlaced
    for "11111111-1111-4111-8111-111111111111"
    tag kitchen
    dish = "Soup"
  then returns "11111111-1111-4111-8111-111111111111"
```

- Leaving the identifier unpinned makes the run unsupported, with the capability `IdentityAllocation`.
- An identifier that is not generated is an ordinary property. Set it on `when` (for example `orderId = "..."`), because `for` only asserts the destination.
- A record response is checked as a subset: list only the fields that matter under `then returns`.
- Write a list property as indented `item` blocks, and an empty list as `<property> none`.

## Reactions, triggers and clocks

The pattern below uses these declarations: a trigger guarded by `where`, a reaction that invokes a command in the same slice, and another that hands over to a command in a different slice:

```play excerpt
reaction OnAlarm
  when OvenAlarm
    ovenId
    level
    produces OvenOverheated
      for "ovens"
      ovenId = ovenId
      level = level
  where level > 5

reaction CoolOnOverheat
  runs as system
  when OvenOverheated
    ovenId
    invokes RequestCooling
      ovenId = ovenId
```

```play excerpt
specification AnAlarmAboveFiveOverheats
  given generated RequestCooling.requestId = "22222222-2222-4222-8222-222222222222"
  when trigger OvenAlarm
    ovenId = "oven-1"
    level = 7
  then OvenOverheated
    for "ovens"
    ovenId = "oven-1"
    level = 7
  then CoolingRequested
    for "22222222-2222-4222-8222-222222222222"
    ovenId = "oven-1"
  then invokes RequestCooling
    ovenId = "oven-1"

specification ALowAlarmDoesNothing
  when trigger OvenAlarm
    ovenId = "oven-1"
    level = 2
  then no events
```

- `given generated <Command>.<property>` pins a generated value for one invocation. Every invocation the cascade reaches needs its own line, written in order, including invocations of commands owned by another slice.
- The cascade runs to a fixed point, but only inside this slice. A command owned by another slice is still decided, but its events are not kept. State the hand-over with `then invokes`.
- Once one `then invokes` is stated, every invocation must be stated.

Scheduled reactions run from the clock. For a reaction declared `every 1 hour`:

```play excerpt
specification TheHourStrikes
  given clock "2026-10-05T07:00:00Z"
  when clock "2026-10-05T09:00:00Z"
  then HourlyCheckDue
    for "ovens"
  then HourlyCheckDue
    for "ovens"
```

`when clock` requires `given clock`. 07:00 is excluded; 08:00 and 09:00 fire at their due times. `given clock` alone fixes "now" for `$context.occurred` and gives the facts in the scenario their occurrence time. A specification that seeds events for a projection mapping `$eventContext.occurred` therefore needs it too; without it the runner reports the specification unsupported ("this fact carries no occurrence time"). Stage renders and runs such a view specification from 6.88, for a clock with whole milliseconds. An older Stage, including one bundled in the `cratis` CLI, skips it with `STAGE-ESM-024`, and then `screenplay specs` is its only proof. Stage still skips a clock with `when append` or `when redelivered`, and does not run `$eventContext.occurred` in a join, or in an `every` mapping whose scope has joins. `given time zone "<IANA id>"` fixes the local day for calendar and `today` rules.

To deliver one existing fact to one reaction again, use `when redelivered <Event> to <Reaction>`:

- Givens are established without firing reactions. Only the named reaction receives the fact, and the fact is not appended again.
- The reaction must observe that event (`PLAY0544`).
- Exactly one given occurrence must match (`PLAY0543`). Narrow it with `for`, values, `stream` or `no stream`.
- A refusal inside a reaction that no branch handles stays assertable as `then error` or `then denied`. A refusal that a branch handles can pass `then no events`.

## Abilities

When a reaction invokes `<System>.<Ability>`, state its answer as a fixture and branch on it:

```play excerpt
specification BookingABerth
  given Harbour.BookBerth returns
    berth = "B-7"
  when append ShipArrived
    shipId = "11111111-1111-4111-8111-111111111111"
  then BerthBooked
    for "11111111-1111-4111-8111-111111111111"
    berth = "B-7"
  then invokes Harbour.BookBerth
    shipId = "11111111-1111-4111-8111-111111111111"

specification HarbourIsFull
  given Harbour.BookBerth answers Full
  when append ShipArrived
    shipId = "11111111-1111-4111-8111-111111111111"
  then HarbourFull
    for "11111111-1111-4111-8111-111111111111"
    shipId = "11111111-1111-4111-8111-111111111111"
```

- `returns` gives the returned fields, `answers <Outcome>` names a declared outcome, and `fails "<reason>"` supplies a failure reason.
- Naming an ability, outcome or field that the system does not declare is `PLAY1017`.
- If a branch reads a value the specification did not script, the run is unsupported.

## Comparing outcomes

- **New facts.** `then <Event>` lines must match the complete count of new facts, in authored order. `then events in any order` relaxes only the order. With other actions, omitting event assertions expects no new facts, even beside state or response assertions. After `when append`, omitting events skips that comparison. Stated events cover only the facts that followed the appended event when the model compiles to a semantic version that runs reactions, as any model with automation does; an earlier version compares them against the appended event itself. `then no events` always excludes the appended event. In an ordinary slice specification, use `then no events` when zero new facts is the promise. A slice specification without graph steps and with no outcome at all does not bind: omitting every `then` is not a no-event assertion. (A `given graph` step makes it a graph specification instead: it binds without a `then`, but then it checks nothing. A graph specification checks only `then graph` and graph `then query`.)
- **Event content.** State every required property (`PLAY0524`). An omitted optional property is asserted absent: it passes when the event has no value for it (absent or `null`) and fails when the event carries one. An older compiler, such as one bundled with an older `cratis` CLI, also fails it when the command records `null` for an absent optional input. `for` checks the occurrence's source, not a payload field. Tags and routes are checked only when stated, including the `no tags` and `no stream` forms. Stage refuses tag expectations in generated specs (`STAGE-ESM-095`).
- **Read models.** The key selects one instance. `then readmodel` compares stated properties; `exactly` also disallows additional properties. `then no readmodel` checks only the named key; other instances may survive, so assert a survivor with its own `then readmodel`. If computing the read model needs a reducer with opaque transitions that the runner cannot execute, the run is unsupported, not passed.
- **Read-model query rows.** Count must be exact; order does not matter, and rows are matched by read model and key. State only relevant properties unless exact matching is part of the contract. A missing property is not an asserted `null`.
- **Refusals.** State at most one and no success outcomes. `then error` covers contract, validation, constraint or generated-identity conflict; a query error must be Validation. A supplied message must match. `then denied` matches authorization denial only. Neither checks the rule's severity.
- **Givens are history.** Establish and project them before the action; compare only facts that follow the action. A `given` event without `for` belongs to the source the action acts on. If its projection needs the event's identity and cannot resolve it, the scenario is unsupported. Set `for` when the location matters.
- **Facts on another source.** For an event a command produces `for <property>`, `given <Event> for <value>` takes that property's type, identifier or not, also when the command is in another slice. A wrong type is `PLAY0273`, which names the event, the expected type and what was found. An older compiler refuses the fact with `PLAY0273` when the property is not the command's identifier; leave the fact out there.
- **Execution order.** Authorization and property rules run before generating values; with `command reads protected`, a missing required view yields Validation before derive/provide, requirements and mappings. An invoked command's rejection does not undo its already accepted triggering fact. An atomic reaction batch that fails commits none of that batch's facts or state; `then error` proves refusal, not rollback. Check rollback separately at the first executable boundary that exposes the resulting world.
- **Determinism.** The clock is UTC and intervals count from the Unix epoch. For ordinary scenarios, `$context.occurred` uses `given clock`; scheduled reactions use their due instant. Pin every reached generated value: the evaluator draws no random values, and an unpinned allocation is unsupported (`IdentityAllocation`).

## Reading a failed or unsupported result

- **Failed.** The report shows expected and actual values for differing properties. `--verbose` (MCP `verbose: true`) adds full snapshots and, when safe, effective fixture provenance for example-based scenarios. `pii` and `secret` values are withheld in both modes. Fix whichever side is wrong, the model or the expectation.
- **Unsupported.** The report names a capability and a reason, for example `IdentityAllocation` or an opaque body. Pin the missing value, or record the outcome as unverified and prove it at the first executable boundary. Never turn the assertion into a weaker one.
- **The model did not bind** (exit code `3` with diagnostics such as `PLAY0524`, a missing required property, or `PLAY0389`, a missing caller). Fix the specification, then run it again.
