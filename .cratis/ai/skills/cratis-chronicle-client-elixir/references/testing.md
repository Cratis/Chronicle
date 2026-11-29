<!-- cratis-ai-managed: skills/cratis-chronicle-client-elixir/references/testing.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Testing against an in-memory kernel

Source: `Cratis/Chronicle.Elixir`: `Source/chronicle/lib/cratis/chronicle/testing.ex`, `testing/case.ex`, `testing/assertions.ex`, `testing/in_memory_kernel.ex`, `testing/integration.ex`, `testing/projections.ex`, and `Documentation/testing.md`.

Requires `cratis_chronicle` 3.13.0. Earlier clients ship no `Cratis.Chronicle.Testing` modules.

## Default: `Cratis.Chronicle.Testing.Case`

Use the case template for ExUnit specs. It starts a real `Cratis.Chronicle.Client` against `Cratis.Chronicle.Testing.InMemoryKernel`, puts the client name in the test context as `:chronicle`, and stops it on exit. Every test gets a unique event store, so it is safe under `async: true`.

```elixir
# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

defmodule MyApp.AccountTest do
  use Cratis.Chronicle.Testing.Case,
    event_types: [MyApp.Events.AccountOpened],
    reducers: [MyApp.Reducers.AccountReducer]

  import Cratis.Chronicle.Testing.Assertions

  test "opening an account appends AccountOpened", %{chronicle: client} do
    :ok =
      Cratis.Chronicle.EventSequences.EventLog.append(
        "account-1",
        %MyApp.Events.AccountOpened{owner_name: "Alice"},
        client: client
      )

    assert_appended(client, MyApp.Events.AccountOpened, event_source_id: "account-1")
  end
end
```

**Pass `client: client` on every call.** Without it the call addresses the default `Cratis.Chronicle.Client` name, not the test's client.

`start_supervised_client/1` (outside ExUnit templates; pair with `stop_supervised_client/1`) accepts `:event_types`, `:event_sources`, `:constraints` (standalone constraint modules), `:reactors`, `:reducers`, `:projections`, `:name`, `:event_store` and `:namespace`.

## Scenarios: one behavior, one `should_*` per test

`use Cratis.Chronicle.Testing.EventScenario` (events and their constraints), `ReadModelScenario` (a projection
or reducer, asked for by module and key) or `ReactorScenario` (what a reactor produced, and whether it failed)
starts the kernel once per spec module (`lifecycle: :per_test` for one per test) and gives the scenario as
`:scenario`. Chain `given_events/3` and `append/3,4`, then assert with `should_be_successful/1`,
`should_have_constraint_violation/1,2`, `should_have_concurrency_violation/1`, `should_have_appended/2,3`,
`should_have_appended_exactly/2`, `should_not_have_appended_any_events/1`, `should_have_tail_sequence_number/2`,
`should_have_read_model/4`, `should_have_observer_failures/1,2`. Only what the `append` added counts, not the
given events. Reusable facts are given contexts (`use Cratis.Chronicle.Testing.Given`) applied with
`given: [Context]`, and `setup: {Module, :function}` prepares fakes. The layout and naming of the files is
`rules/specs.elixir.md`.

## Waiting and reading

An append returns once the event is committed; reactors and reducers run afterward in `Cratis.Chronicle.Testing.Dispatcher`, synchronously after each committed append. Call `Cratis.Chronicle.Testing.wait_for_observers(client)` before asserting on their effects; it is a sleep-free barrier that returns `{:error, failures}` when a reactor or reducer raised.

- `Cratis.Chronicle.Testing.read_model(client, ReducerModule, key)` reads the state a **reducer** built, keyed by event source id.
- `Cratis.Chronicle.Testing.appended_events(client, event_source_id)` returns decoded `Cratis.Chronicle.Events.AppendedEvent` structs.

## Assertions

`assert_appended/3` and `refute_appended/3` take a matcher: an exact event struct (`==`), an event type module, or a one-arity predicate; options include `:event_source_id` and `:count`. `assert_constraint_violation(result, constraint_name \\ nil)` and `assert_concurrency_violation(result)` match the `{:error, {:constraint_violations, _}}` and `{:error, {:concurrency_violations, _}}` append results.

## What the in-memory kernel does not model

Appends, reads, the tail lookups, concurrency scopes (including `expecting_no_matching_event/1`), and `unique/2` and `unique_event_type/1` constraints are modeled. **Everything else returns `{:error, {:not_supported_in_memory, rpc}}`**: `closes_stream` constraints, `ReadModels` queries and `Projections` queries. A spec that passes against it proves client logic, not kernel behavior.

`Cratis.Chronicle.Testing.Projections.apply_event(ReadModel, instance_or_nil, event)` folds one event through the supported subset of a read model's declarations (`from/2` with `:set`, `:add`, `:subtract`, `:count`, `:increment`, `:decrement`, `:clear`, AutoMap, and `removed_with/2`). `join/2`, `children/2`, `from_every/1` and `removed_with_join/2` raise `Cratis.Chronicle.Testing.UnsupportedProjectionOperation`; test those against a real kernel.

## Real kernel: `Cratis.Chronicle.Testing.Integration`

Tag these specs `@moduletag :integration`. `Cratis.Chronicle.Testing.Integration.setup_isolated_client(opts, client \\ Cratis.Chronicle.Client)` starts a real client with a unique event store and namespace, reading `CHRONICLE_INTEGRATION_CONNECTION_STRING` unless `:connection_string` is given, and waits for registration. Use `append_with_result/3` then `Integration.wait_for_observers(result.sequence_number, client: client)`; do not sleep. The stores it creates are not deleted afterward because the kernel has no delete call.

`Chronicle` adopts `Cratis.Chronicle.Behaviour`, so code that only needs to be observed calling the facade can use a Mox mock (`Mox.defmock(Mock, for: Cratis.Chronicle.Behaviour)`); Mox is not a dependency of the client.
