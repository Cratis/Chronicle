<!-- cratis-ai-managed: skills/cratis-chronicle-constrain-append/references/elixir.md -->
# Constrain an append in Elixir

## Reserve and release a field

Names are illustrative. Keep a single-field reservation on the event struct. Use the locker ID as the append source, not as a constrained field.

```elixir
defmodule CodeAssigned do
  use Cratis.Chronicle.Events.EventType, id: "code-assigned"
  schema do
    field :code, :string
  end
  unique(:code, name: "pickup-code", message: "Pickup code already assigned")
end

defmodule LockerEmptied do
  use Cratis.Chronicle.Events.EventType, id: "locker-emptied"
  schema do
  end
  remove_constraint("pickup-code")
end
```

Supervise `{Cratis.Chronicle.Client, connection_string: "chronicle://localhost:35000", event_store: "lockers", event_types: [CodeAssigned, LockerEmptied]}`. Alternatively use application discovery (`otp_app: :my_app`) or loaded-module discovery. Include removal and reopening events too. With a standalone definition, include `constraints: [LockerRules]` for explicit registration.

The default `:per_event_source` mode replaces that owner's previous claim; reclaiming its value succeeds. Comparison is case-sensitive, with no extra scope dimensions. Without `:name`, a field rule takes its first field's name; a type rule takes the event type ID. Prefer the macros over the equivalent accumulating attributes (`@unique`, `@unique_event_type`, `@remove_constraint`, `@closes_stream`) for option checks.

## Shared tuples, retained values and lifecycle rules

Use a dedicated module **instead of** the simple rule above when several events claim the same tuple. Each participating module is a registered event struct with the indicated fields.

```elixir
defmodule LockerRules do
  use Cratis.Chronicle.Events.Constraint
  alias Cratis.Chronicle.Events.ConstraintViolation

  unique name: "depot-code", mode: :per_value, ignore_casing: true,
         scope: [:per_event_source_type, :per_event_stream_id],
         event_sequences: ["event-log"], message: {__MODULE__, :taken} do
    on(CodeIssued, [:depot, :code])
    on(CodeImported, [:site, :token])
    removed_with(CodeRevoked, properties: [:site, :token])
    removed_with(LockerEmptied)
  end

  unique_event_type(PickupCompleted, name: "pickup-outcome")
  unique_event_type(PickupCancelled, name: "pickup-outcome")
  removed_with(LockerRefilled)

  def taken(violation) do
    field = ConstraintViolation.details(violation)[:property_name]
    "Already reserved: #{field}"
  end
end
```

- `on/2` accepts one field or an ordered list; specify each event once per block. Field atoms map to camelCase payload keys. Model-bound equivalent: `unique([:depot, :code], name: "depot-code", mode: :per_value)`. Align tuple positions even when names differ.
- In `:per_value` mode the owner retains each claim. `removed_with/2` inside the block releases just the carried tuple; omitted or empty properties release all for the source in scope. On a removal event use `remove_constraint("depot-code", properties: [:site, :token])`; repeat declarations for different named rules. Declare each applicable remover.
- `unique_event_type()` on an event limits it to once per source and scope. Sharing `name: "pickup-outcome"` makes the alternatives mutually exclusive. In a dedicated module `name:` is required; top-level `removed_with/1` follows the occurrence declaration, without properties. Release permits a new cycle.
- On value or occurrence rules `scope:` accepts one dimension or a list: `:per_event_source_type`, `:per_event_stream_type`, `:per_event_stream_id`. Each selected dimension must match for a conflict. `event_sequences: ["event-log"]` restricts enforcement to the log; list other sequence IDs when needed. Omit for all sequences (independent claims).
- A string `message:` replaces the message literally. For dynamic text use an exported one-argument callback as above; the client calls it with the raw violation when resolving the append response. Don't rely on string-template interpolation.

## Close a write scope

Inside a closing event struct with a `:route` field:

```elixir
closes_stream(name: "route-retired", dimensions: [:event_source_type, :event_stream_id],
  event_stream_id_from: :route, reopened_by: [RouteRestored], event_sequences: ["event-log"])
```

`closes_stream()` instead closes by append source ID, stream type and stream ID together. Choose any combination of `:event_source_id`, `:event_source_type`, `:event_stream_type`, `:event_stream_id`. A payload stream ID implies the stream-ID dimension; supply a nonempty ID on the closer and every reopener. The owner name defaults to the closing event type ID; share a name only with identical dimensions and payload mapping. Reopeners lift only this owner's closure in the matching scope. Registration doesn't close historical scopes.

To reopen, append a `reopened_by` event (here `RouteRestored`, carrying the same `:route`) to the same scope. `Cratis.Chronicle.EventSequences.Streams.closed/1` lists closures; `origin: :closing_event` marks one owned by a closing event. `Streams.reopen_scope/2` lifts only a manual completion (`Streams.complete_scope/1` or `EventLog.complete_stream/3`); for this rule's closure it returns `{:error, :closed_by_event}`.

## Inspect and prove enforcement

`Cratis.Chronicle.Events.Constraints.from_event_types([CodeAssigned, LockerEmptied])` and `from_constraint_modules([LockerRules])` build local definition lists; inspect `definition.name`. `Constraints.register(channel, store, definitions)` sends definitions on an established channel; prefer client setup. Local metadata isn't proof of enforcement.

```elixir
alias Cratis.Chronicle.EventSequences.EventLog
:ok = EventLog.append("locker-a", %CodeAssigned{code: "P9"})
{:error, %{constraint_violations: [%{constraint_name: "pickup-code"} = violation]}} =
  EventLog.append_with_result("locker-b", %CodeAssigned{code: "P9"})
:ok = EventLog.append("locker-a", %LockerEmptied{})
:ok = EventLog.append("locker-b", %CodeAssigned{code: "P9"})
```

Run this check in an empty test namespace. In application code handle other errors separately. `append_many_with_result/3` gives the same structured outcome for a single-source batch; rejection doesn't commit a prefix. Inspect `violation.event_type_id`, `sequence_number`, `message` and `details`. `ConstraintViolation.details/1` normalizes `:property_name`, `:property_value`, `:closed_by`, `:closed_at_sequence_number`, retaining other string keys. Don't expose sensitive values.

## Not supported in this SDK

- No constraint-kind or retry-after field on normalized append results. Match the named business rule within `constraint_violations`; keep `concurrency_violations`, `errors` and transport failures separate. Don't infer a collision from generic failure. For confirmed index unavailability, back off and preserve the request's idempotency identity.
- No standalone closing-event builder: put `closes_stream/1` on the closing event. No event-log shortcut on constraint declarations: specify `event_sequences: ["event-log"]`.
- No high-level constraint reindex call: have an authorized operator POST `/api/events/constraints/operator/reindex-constraints` with `eventStore`, `namespace`, `eventSequenceId` and `constraintNames` (empty means all applicable). Check command success and follow the returned `response` job ID in Workbench to completion before retesting contention.
