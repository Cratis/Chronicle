<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/elixir.md -->
# Exercise the backend in Elixir

## Contents

- Setup
- Command scenario
- Command result assertions
- Appended events
- Seeding before the act
- Query scenario
- Event scenario
- Read-model scenario
- Reactor scenario
- Running kernel and HTTP host
- Value assertions
- Not supported in this SDK

Module, event and constraint names below (`Rooms.*`, `BookRoom`, `RoomBooked`, `"one-booking-per-slot"`) are illustrative.

## Setup

The harnesses ship inside the `cratis_arc` and `cratis_chronicle` libraries; no separate test package. Every scenario starts a real Chronicle client against Chronicle's in-memory kernel: appends, constraints (`:unique`, `:unique_event_type`), every concurrency-scope dimension and sequence numbers are real; reactors and reducers run synchronously after each committed append.

The in-memory kernel models appends, reads, concurrency scopes and the two uniqueness constraints. An operation it does not model is answered with `{:error, {:not_supported_in_memory, rpc}}`: most prominently read-model and projection queries, and also copying events from one event source to another within a sequence, and compensation. `closes_stream` constraints are the exception: they are dropped without an error, so an append to a closed stream is not rejected by `closes_stream`; the modelled constraints and the concurrency scope can still reject it. Prove those against a running kernel with the integration helper (see Running kernel and HTTP host).

Specs are `.exs` scripts beside the code, named `for_<unit>/when_<behavior>/<and|with|without>_<condition>.exs`, where `<unit>` is the `snake_case` name of the file under spec (`for_book_room`), like every Elixir file; the spec's module name mirrors its path in PascalCase (`Rooms.Booking.ForBookRoom.WhenBooking.WithAFreeSlot`), so it never clashes with the module it specs and is never named `...Test`. One scenario is one file, each case `test "should ..."`; never put `when` in a file name or in a folder that is not `when_`. Point Mix at them:

```elixir
# mix.exs, inside project/0
test_paths: ["lib"],
test_load_filters: [&(String.contains?(&1, "/for_") and not String.contains?(&1, "/given/"))],
test_ignore_filters: [&String.contains?(&1, "/given/")]
```

`test_load_filters` replaces the default `*_test.exs` pattern; a spec that matches no filter is skipped with only a warning, so confirm a scoped `mix test` reports a nonzero test count. With `test_paths: ["lib"]` the helper is `lib/test_helper.exs`; add the `.exs` files to the formatter inputs. Load given contexts one way only: either one sorted loader in the helper, or `Code.require_file/2` from each spec, never both.

```elixir
# lib/test_helper.exs
ExUnit.start()
for file <- Path.wildcard("lib/**/given/*.exs") |> Enum.sort(), do: Code.require_file(file)
```

Scenario `use` options, shared by every scenario module below:

- `:application` — the `Cratis.Arc.Application` module; required for the Arc scenarios, absent for the Chronicle ones.
- `:lifecycle` — `:shared` (default) starts the kernel and runs the act once in `setup_all`; `:per_test` uses `setup` so each test gets a fresh kernel. Use `:per_test` only when tests must not share state.
- `:given` — given contexts applied in order before your own `setup_all` (see Seeding before the act).
- `:setup` — `{module, function}`, called with the client before the given contexts, in the setup process: start a stand-in with `start_supervised!/1`, return a map or keyword list that joins the test context, or `:ok`.
- `:async` — default `true`; safe because each module (or test) has its own kernel. Set `false` if `:setup` touches global state such as application env.
- Every option of `Cratis.Chronicle.Testing.start_supervised_client/1`: `:event_types`, `:event_sources`, `:constraints` (standalone constraint modules), `:reactors`, `:reducers`, `:event_store`, `:namespace`, `:name`. Register every event type the spec appends or matches. It returns `{:ok, client}`; when you start a client yourself outside a scenario or case template, stop it with `stop_supervised_client(client)` in `on_exit`.

An application with the same options in every spec wraps them once, so a spec states only its given contexts and its behavior:

```elixir
defmodule Parking.Scenario do
  defmacro __using__(opts) do
    quote do
      use Cratis.Arc.Test.CommandScenario,
          [application: Parking.Arc, event_types: Parking.Events.all(), setup: {Parking.Scenario, :setup}] ++ unquote(opts)
    end
  end

  def setup(_client), do: :ok  # a fixed clock, a stand-in for an integration, application env
end
```

A spec that needs another caller says so in the act (`execute(scenario, command, as: principal("tester", ["admin"]))`); the wrapper's default is the common one. The wrapper compiles in `test/support`.

`use` puts the scenario in the context as `:scenario` and imports the scenario module (Arc scenarios also import `Cratis.Arc.Test.Should`). A scenario is an immutable value: given and act functions return the next scenario, `should_*` functions check it and return it, so they pipe.

## Command scenario

Default path. The command runs once through the real pipeline: binding, validation, authorization, `provide/2`, `handle/2`, the Chronicle append and the reactors it triggers.

```elixir
defmodule Rooms.Booking.ForBookRoom.WhenBooking.WithAFreeSlot do
  use Cratis.Arc.Test.CommandScenario,
    application: Rooms.Arc,
    event_types: [Rooms.Booking.RoomBooked]

  alias Rooms.Booking.{BookRoom, RoomBooked}

  setup_all %{scenario: scenario} do
    scenario =
      execute(scenario, %BookRoom{room_id: "room-1", slot: "09:00"}, as: principal("planner", ["booker"]))

    %{scenario: scenario}
  end

  test "should succeed", %{scenario: scenario}, do: should_be_successful(scenario)

  test "should book the slot", %{scenario: scenario} do
    should_have_appended(scenario, &match?(%RoomBooked{slot: "09:00"}, &1), event_source_id: "room-1")
  end
end
```

- `execute(scenario, command, opts)` — `command` is a struct, or `{Module, wire_map}` to bind from the wire shape (string keys) first. Waits for observers before returning.
- `as:` — the `Cratis.Arc.Principal`; omitted means anonymous. `principal(name, roles)` builds an authenticated one whose id and name are `name` (defaults `"tester"`, `[]`). For claims or acting on behalf, build `%Cratis.Arc.Principal{}` or `Cratis.Arc.Principal.new(id, name, roles: [...], claims: %{...})`.
- `tenant:` — run under a named tenant; it selects that tenant's Chronicle namespace, so the in-memory log is separate from the default one (see Seeding before the act).
- `validate_only: true` — authorize and validate only; no `provide/2`, no `handle/2`, nothing appended. Use for "this input is refused".
- `correlation_id:`, `causation_id:`, `metadata:` — context values; the correlation id is echoed on the result.
- `allowed_severity:` — validation results at or below this severity value are dropped (information `1`, warning `2`, error `3`). By default any result, even a warning, refuses the command.
- `chronicle:` — overrides the Chronicle options; the scenario already supplies its client.
- `result(scenario)` — the raw `Cratis.Arc.CommandResult` (`authorized?`, `validation_results`, `exception_messages`, `authorization_failure_reason`, `response`, `events`, `correlation_id`) for bespoke assertions.
- Arc has no dependency injection: handlers call modules directly. To replace a dependency, start a stand-in in `:setup` and have the code reach it through application configuration (with `async: false`).
- Exposed exception details are application configuration: `config :rooms, Rooms.Arc, expose_exceptions: true` in the test config; otherwise messages are a generic "unexpected error" text.

## Command result assertions

- `should_be_successful/1`, `should_not_be_successful/1` — authorized, valid, no exceptions (or not). Prefer a specific refusal assertion.
- `should_have_validation_errors(scenario, expectation)` — refused by validation; `expectation` is omitted, a member atom (`:slot`), or a substring of a message. Constraint and concurrency violations do not count here.
- `should_have_constraint_violation(scenario, name)` — the append was refused by a constraint; `name` optional.
- `should_have_concurrency_violation/1` — the append conflicted with the command's concurrency scope.
- `should_not_be_authorized/1` — refused before the command ran.
- `should_have_exception(scenario, text)` — failed with an exception; `text` optional and matched as a substring (the generic message unless exceptions are exposed).
- `should_respond_with(scenario, expected)` — `expected` is a 1-arity predicate, a map whose keys and values must all be in the response, or any value compared with `===` (`nil` for "no response").
- Reason, exact message, authorized flag, no exceptions: assert on `result(scenario)`, for example `result(scenario).validation_results |> should_each_conform_to(&(&1.reason == "rule"))`; `reason` is one of `"rule"`, `"concurrencyViolation"`, `"constraintViolation"`, `"validatorFailed"`, `"dependencyUnavailable"`, `"malformedRequest"`, `"frameworkFailure"`, and `reason_detail` holds the constraint name for constraint violations.

## Appended events

Only events appended by the act (and by reactors it triggered) count; given events never do. A matcher is an exact struct (compared with `==`, so every field must match), an event type module, or a 1-arity predicate; use `&match?(%RoomBooked{slot: "09:00"}, &1)` for a partial match.

- `should_have_appended(scenario, matcher, opts)` — at least one match; `event_source_id:` limits to one source, `count:` requires exactly that many.
- `should_have_appended_exactly(scenario, matchers)` — exactly these events, in this order.
- `should_not_have_appended(scenario, matcher, opts)` and `should_not_have_appended_any_events/1` — pair one with every refusal of an event-writing command.
- Raw list: `Cratis.Chronicle.Testing.appended_events(scenario.client, event_source_id)` returns `Cratis.Chronicle.Events.AppendedEvent` structs (all events for the source, including given ones).
- Tail sequence number after a command: `Cratis.Chronicle.EventSequences.EventLog.get_tail_sequence_number(nil, client: scenario.client)` returns `{:ok, n}` (counted from 0). The Event scenario has a dedicated assertion.

## Seeding before the act

- `given_events(scenario, event_source_id, event_or_events)` — appends history, then lets observers run. A refused given append fails setup, so given history must itself satisfy the constraints.
- Given contexts — reusable facts named for the situation, in `for_<Unit>/given/<situation>.exs`:

```elixir
defmodule Rooms.Booking.ForBookRoom.Given.ABookedSlot do
  use Cratis.Arc.Test.Given

  @impl true
  def given(scenario), do: given_events(scenario, "room-1", %Rooms.Booking.RoomBooked{slot: "09:00"})
end
```

  Apply with `given: [Rooms.Booking.ForBookRoom.Given.ABookedSlot]`, or in a pipeline with `given(scenario, context)`, where a context is a module (`given/1`), `{module, argument}` (`given/2`) or a 1-arity function. A context composes others with `given_context/2`. Chronicle-only specs use `Cratis.Chronicle.Testing.Given` the same way.
- Read models and decision reads: there is no pinning; seed the events they fold. Reducer read models fold from given events in memory; decision reads fold from the log on the client.
- Refusals: seed history that the real constraint or concurrency scope rejects (for example a booked slot, then book it again) rather than simulating a refusal.
- Routed, tagged or tenant history: `given_events/3` takes no routing options and writes to the default namespace. Append directly in `setup_all`, then wait:

```elixir
:ok = Cratis.Chronicle.EventSequences.EventLog.append_many("room-1", [%RoomBooked{slot: "09:00"}],
  client: scenario.client, namespace: "tenant-a", tags: ["vip"])
:ok = Cratis.Chronicle.Testing.wait_for_observers(scenario.client)
```

  Other append options: `event_stream_type:`, `event_stream_id:`, `event_source_type:`, `event_source:`, `event_stream:`, `occurred:`, `subject:`.

## Query scenario

`use Cratis.Arc.Test.QueryScenario` takes the same options as the command scenario. The query runs through the real pipeline (arguments, authorization, paging, sorting) once.

```elixir
setup_all %{scenario: scenario} do
  %{scenario: query(scenario, Rooms.Booking.Bookings, :for_room, %{room_id: "room-1"},
      as: principal("planner", ["booker"]), page: 0, page_size: 10, sort_by: "slot", sort_direction: :asc)}
end

test "should return the first page", %{scenario: scenario}, do: should_return_items(scenario, 10)
```

- `query(scenario, read_model, name, args, opts)` — `args` keyed by atoms or strings; `as:` and the command context options (`tenant:`, `correlation_id:`, ...) apply; `page:`/`page_size:` are zero-based; `sort_by:` is the camelCase field name; `sort_direction:` is `:asc` or `:desc`.
- `should_return(scenario, expected)` — a 1-arity predicate on the data, or `===` (a list compared as a whole); `should_return_items(scenario, count)`; `should_return_nothing/1` (`nil` or `[]`); `should_be_ready/1`; `should_be_successful/1`, `should_not_be_successful/1`, `should_not_be_authorized/1`, `should_have_validation_errors/1,2`.
- Paging and the raw result: `result(scenario)` is a `Cratis.Arc.QueryResult`; `result(scenario).paging` is `%{page:, size:, total_items:}`.
- An `observe` query returns its current result once; emissions are tested through the host (see Running kernel and HTTP host).
- The in-memory kernel has no read-model query surface: a query that reads Chronicle read models (`Cratis.Chronicle.all/2`, `Cratis.Chronicle.read_model/3`) cannot run here. Use this scenario for queries over state the application keeps itself, or for arguments and authorization; verify Chronicle-backed queries against a real kernel.

## Event scenario

`use Cratis.Chronicle.Testing.EventScenario` — for the event log and the constraints on it, without a command.

```elixir
defmodule Rooms.Booking.ForRoomBooked.WhenBookingATakenSlot do
  use Cratis.Chronicle.Testing.EventScenario, event_types: [Rooms.Booking.RoomBooked]

  alias Rooms.Booking.RoomBooked

  setup_all %{scenario: scenario} do
    scenario =
      scenario
      |> given_events("room-1", %RoomBooked{slot: "09:00"})
      |> append("room-1", %RoomBooked{slot: "09:00"})

    %{scenario: scenario}
  end

  test "should be refused by the constraint", %{scenario: scenario} do
    should_have_constraint_violation(scenario, "one-booking-per-slot")
  end

  test "should keep only the first event", %{scenario: scenario} do
    should_have_tail_sequence_number(scenario, 0)
  end
end
```

- `append(scenario, event_source_id, event_or_events, opts)` — the act; `opts` are the event-log append options, including `concurrency_scope:` (keyword with `:sequence_number`, `:event_source_id`, `:event_stream_type`, `:event_stream_id`, `:event_source_type`, `:event_types`). `result(scenario)` is `:ok` or `{:error, reason}`.
- `should_be_successful/1`, `should_have_constraint_violation(scenario, name)`, `should_have_concurrency_violation/1`.
- `should_have_appended/2,3`, `should_not_have_appended/2,3`, `should_have_appended_exactly/2`, `should_not_have_appended_any_events/1` — as in Appended events.
- `should_have_tail_sequence_number(scenario, n)` — the whole log's last sequence number, from 0.
- `should_not_have_observer_failures/1` — no reactor or reducer raised during the append.
- Fidelity: `:unique` (case-insensitive, scoped, respecting removal) and `:unique_event_type` constraints and every concurrency dimension are enforced; `closes_stream` constraints are not (use a real kernel).

## Read-model scenario

`use Cratis.Chronicle.Testing.ReadModelScenario` — given events, then the read model they produce. Pass `reducers:` for reducer-built models; projection read models need no option: there is no `:projections` option, and nothing is registered for them.

```elixir
use Cratis.Chronicle.Testing.ReadModelScenario,
  event_types: [Rooms.Booking.RoomBooked, Rooms.Booking.BookingCancelled],
  reducers: [Rooms.Booking.OccupancyReducer]

setup_all %{scenario: scenario} do
  %{scenario: given_events(scenario, "room-1", [%RoomBooked{slot: "09:00"}, %RoomBooked{slot: "10:00"}])}
end

test "should count both bookings", %{scenario: scenario} do
  should_have_read_model(scenario, Rooms.Booking.OccupancyReducer, "room-1", %{booked: 2})
end
```

- Pass the read model module for a projection and the reducer module for a reducer.
- A projection read model is folded on demand: the events appended to the event source named by `key` are applied in order through that module's own projection definition, so the key is the event source id. A reducer read model is kept as events are appended and read by its key, the event source id unless the reducer is keyed otherwise.
- `read_model(scenario, module, key)` — the instance or `nil`.
- `should_have_read_model(scenario, module, key, expected)` — `expected` is a 1-arity predicate, a struct (`===`, exact), or a map whose keys and values must all be present (partial).
- `should_not_have_read_model(scenario, module, key)`.
- Projection subset: `from/2` (set, set once, add, subtract, count, increment, decrement, remove, clear), auto-map and `removed_with/2`. `join`, `children`, `from_every`, `removed_with_join` and keys or values taken from the event context raise `Cratis.Chronicle.Testing.UnsupportedProjectionOperation`; spec those against a real kernel.

## Reactor scenario

`use Cratis.Chronicle.Testing.ReactorScenario, reactors: [...]` — append events; the registered reactors run synchronously; assert their observable effects.

```elixir
use Cratis.Chronicle.Testing.ReactorScenario,
  event_types: [Rooms.Booking.RoomBooked, Rooms.Booking.CleaningScheduled],
  reactors: [Rooms.Booking.ScheduleCleaning]

setup_all %{scenario: scenario} do
  %{scenario: append(scenario, "room-1", %Rooms.Booking.RoomBooked{slot: "09:00"})}
end

test "should schedule cleaning", %{scenario: scenario} do
  should_have_appended(scenario, Rooms.Booking.CleaningScheduled, event_source_id: "room-1")
end

test "should not fail", %{scenario: scenario}, do: should_not_have_observer_failures(scenario)
```

- Available: `given/2`, `given_events/3`, `append/3,4`, `should_have_appended/2,3`, `should_not_have_appended/2,3`, `should_have_appended_exactly/2`, `should_not_have_appended_any_events/1`, `should_have_tail_sequence_number/2`, `should_not_have_observer_failures/1`, and `should_have_observer_failures(scenario, module)` for a reactor expected to fail (failures are `{:reactor | :reducer, module, reason}`; `module` optional).
- Reactors also run on given events; only events appended after the act count as produced.
- Side effects on integrations: start a stand-in through `:setup` and read it in the test.

## Running kernel and HTTP host

In-memory, one kernel per test without scenarios: `use Cratis.Chronicle.Testing.Case, event_types: [...], async: true` puts the client in the context as `:chronicle`; `use Cratis.Arc.Test.Case, application: Rooms.Arc, ...` also puts a `Cratis.Arc.Test.Scenario` as `:arc`. Then use `Cratis.Arc.Test.execute(arc, command, opts)`, `query(arc, read_model, name, args, opts)`, `assert_success/1`, `assert_invalid(result, member)`, `assert_forbidden/1`, `assert_appended(arc, matcher, opts)`, `refute_appended/3`, `wait_for_observers/1`; Chronicle-only: `Cratis.Chronicle.Testing.Assertions` (`assert_appended(client, matcher, opts)`, `refute_appended/3`, `assert_constraint_violation(result, name)`, `assert_concurrency_violation/1`) and `Cratis.Chronicle.Testing.wait_for_observers(client)` (`:ok` or `{:error, failures}`).

HTTP host and LiveView: add `configure: true` to `Cratis.Arc.Test.Case` so the application's own configuration points at the test client, and `observable: true` to start the application's supervisor for observable queries (not when the application's supervision tree already starts it). Both are global, so set `async: false`. Drive the router or endpoint with `Plug.Test`/`Phoenix.ConnTest` or `Phoenix.LiveViewTest` (which needs `lazy_html` in test dependencies):

```elixir
conn =
  conn(:post, "/api/booking/book-room", Jason.encode!(%{roomId: "room-1", slot: "09:00"}))
  |> put_req_header("content-type", "application/json")
  |> Rooms.Router.call(Rooms.Router.init([]))
```

Real kernel, for what the in-memory kernel does not model (Chronicle-backed queries, the projection engine, `closes_stream`). Here `RoomScheduleProjection` is the application’s standalone projection that maps `RoomBooked.slot` into `RoomSchedule.slot` under the event source key.

```elixir
@moduletag :integration

setup do
  {:ok, client} =
    Cratis.Chronicle.Testing.Integration.setup_isolated_client(
      event_types: [Rooms.Booking.RoomBooked],
      read_models: [Rooms.Booking.RoomSchedule],
      projections: [Rooms.Booking.RoomScheduleProjection]
    )

  %{chronicle: client}
end

test "should project the booking", %{chronicle: client} do
  {:ok, %{sequence_number: n}} =
    Cratis.Chronicle.EventSequences.EventLog.append_with_result("room-1", %Rooms.Booking.RoomBooked{slot: "09:00"}, client: client)

  assert {:ok, %{success: true, failed_partitions: []}} =
           Cratis.Chronicle.Testing.Integration.wait_for_observers(n, client: client)

  assert {:ok, %Rooms.Booking.RoomSchedule{slot: "09:00"}} =
           Cratis.Chronicle.ReadModels.get(Rooms.Booking.RoomSchedule, "room-1", client: client)
end
```

- `setup_isolated_client(opts, client_name)` — a unique event store and namespace per call; connection from `CHRONICLE_INTEGRATION_CONNECTION_STRING` or `connection_string:`; `registration_timeout:` defaults to 10 000 ms; stops on exit; the store and namespace are left behind. The client registers under `client_name` (default `Cratis.Chronicle.Client`), so give concurrent tests distinct names.
- `wait_for_observers(sequence_number, opts)` returns `{:ok, %{success: boolean, failed_partitions: [...]}}` — check `success`. `EventLog.append_and_wait_for_completion/3` appends and waits in one call; `get_tail_sequence_number/2` and `get_next_sequence_number/2` read positions.
- Exclude integration specs unless a kernel is configured: `ExUnit.start(exclude: [integration: true])` when the variable is unset.
- To run an Arc query against the real kernel, call `Cratis.Arc.query(Rooms.Arc, read_model, name, args, chronicle: [client: client])`.

## Value assertions

`Cratis.Arc.Test.Should` (imported by the Arc scenarios; `import` it elsewhere) takes the value first, returns it, and raises an `ExUnit.AssertionError`: `should_equal/2` (`===`), `should_not_equal/2`, `should_be_true/1`, `should_be_false/1`, `should_be_nil/1`, `should_not_be_nil/1`, `should_be_empty/1`, `should_not_be_empty/1`, `should_contain/2`, `should_not_contain/2`, `should_contain_only/2`, `should_contain_single_item/1`, `should_each_conform_to/2`, `should_start_with/2`, `should_end_with/2`, `should_match/2` (a macro taking a pattern; variables are not bound), `should_satisfy/2`, `should_be_of_type/2` (a struct module or `:atom`, `:binary`, `:bitstring`, `:boolean`, `:float`, `:function`, `:integer`, `:list`, `:map`, `:number`, `:pid`, `:reference`, `:tuple`), `should_be_greater_than/2`, `should_be_greater_than_or_equal/2`, `should_be_less_than/2`, `should_be_less_than_or_equal/2`, `should_be_in_range/2`, `should_not_be_in_range/2`. Chronicle-only projects without Arc use ExUnit `assert`.

## Not supported in this SDK

- Fix the clock — keep time out of the decision: pass it in the command, or read it through a module a `:setup` stand-in replaces.
- Pin a generated value — generate the id in the spec with `Cratis.Arc.new_id()` and put it in the command.
- Pin a read model, seed a read-model instance, all instances — seed the events it folds; read each key.
- Serialization round trip of the response — bind the input with `{Module, wire_map}`; for the full wire shape go through the HTTP host.
- Validation-reason and exact-message assertions, operations executed or compensated — assert on `result(scenario)` fields; there are no command operations.
- Completed stream, `closes_stream` constraints — integration spec against a real kernel.
- Simulated store refusal, competing appends — provoke the real refusal with given history.
- Observing query emissions — query once for the current result; test pushes through the host with `observable: true`.
- Strict subscription or fidelity, observing other scenarios, projection defined for one scenario — evaluate the real read model; use an integration spec for unsupported projection shapes.
- Reactor batches, partition outcomes, redelivery, produced commands — assert appended events and observer failures; prove idempotency by appending the triggering event twice.
- Slice; Decision and validator checks without the pipeline; Authorization check and wiring check — use the command scenario (`validate_only: true` for validation and authorization), and call pure decision functions directly in ExUnit.
- Occurrence scenario; Graph scenario and graph substitutes — no harness; use an integration spec against a real kernel.
