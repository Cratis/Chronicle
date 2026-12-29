<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/elixir.md -->
# Deliver a slice in Elixir

## Contents

- Setup
- Layout
- State change
- Event source
- State view
- Reactions
- Specifications
- Client
- Gates
- See it running
- Not supported in this SDK

Names below (`Parking`, `Permits/Issuing/Issue`, `PermitIssued`) are illustrative; use the application's own.

## Setup

- Depend on `cratis_arc`; it brings the Chronicle client. `mix igniter.install cratis_arc` adds the dependency and the analyzer compiler; `mix cratis_arc.install` adds only the analyzer.
- Declare the Arc application once. It discovers every command and read model in the OTP app; there is no registration list:

```elixir
defmodule Parking.Arc do
  use Cratis.Arc.Application, otp_app: :parking
end
```

- Supervise the Chronicle client first, then the Arc application, then the endpoint. `otp_app:` on the client discovers event types, reactors, reducers and read models:

```elixir
children = [
  {Cratis.Chronicle.Client,
   connection_string: Application.fetch_env!(:parking, :chronicle_connection_string),
   event_store: "parking", otp_app: :parking},
  Parking.Arc,
  ParkingWeb.Endpoint
]
```

- Mount `plug Cratis.Arc.Plug, application: Parking.Arc` in the endpoint before the router. Other requests pass through.
- Routes come from module names: `segments_to_skip` (default `1`, the app name) leading segments are dropped and the rest is kebab-cased under `route_prefix` (default `"api"`). `Parking.Permits.Issuing.Issue.IssuePermit` is `POST /api/permits/issuing/issue/issue-permit`.
- Specs use the in-memory kernel, so do not start the real Chronicle client in the test environment (guard the child with a config flag).
- `.formatter.exs`: `import_deps: [:cratis_arc]` keeps `field`, `authorize` and `response` free of parentheses. Add `locals_without_parens: [unique: 1, unique: 2, from: 2]` for Chronicle's macros, which are not exported.

## Layout

One slice is one folder under `lib/<app>/`, mirroring `<Module>/<Feature>/<Slice>/`. The namespace after `segments_to_skip` is what Arc and its event model read as module, feature and slice, so keep module names and folders in step. With colocated proxies the generated TypeScript and the hand-written screen sit beside the Elixir:

```text
lib/parking/permits/issuing/permit_id.ex              shared concept (feature level)
lib/parking/permits/issuing/issue/issue_permit.ex     command
lib/parking/permits/issuing/issue/permit_issued.ex    event type
lib/parking/permits/issuing/issue/IssuePermit.ts     generated, never edited
lib/parking/permits/issuing/issue/index.ts           generated re-exports
lib/parking/permits/issuing/issue/IssuePermitForm.tsx  the screen, by hand
lib/parking/permits/issuing/active/active_permit.ex   Chronicle read model
lib/parking/permits/issuing/active/active_permits.ex  Arc queries
frontend/src/                                        app shell and composition page
```

- Name an Elixir file in `snake_case` for the module it holds (`issue_permit.ex` holds `IssuePermit`): that is Elixir's convention, and Phoenix finds a LiveView's template by the underscored module name. The generated TypeScript beside it keeps TypeScript's names (`IssuePermit.ts`). Folders are `snake_case` too, as the namespace is read from them. To keep a slice's command and events in one file, and for naming, privacy and development seeds, read [Structure a module and its slices](elixir-structure.md); for LiveView pages, dialogs and components, [LiveView screens](elixir-screens.md).
- Mix compiles only `.ex`, so `.ts`/`.tsx` in `lib` are ignored by Mix and the code reloader.
- `package.json` and `node_modules` go at the project root, above `lib`, so every slice resolves `@cratis/arc` upwards. Include `lib/**/*.ts` and `lib/**/*.tsx` in `tsconfig.json` and the bundler, next to the app shell.
- The app shell (providers, routes, the page that picks a slice) stays in its own folder and is the only code that knows every slice.
- A shared concept is `use Cratis.Chronicle.Concept, type: :uuid, event_source_id: true` at feature level.
- There is no application template; follow this layout unless the project already has another.

## State change

The command is one module: fields, rules and the decision. Detail lives in `cratis-arc-declare-command`, `cratis-arc-validate-command` and `cratis-arc-authorize-request` (where installed).

```elixir
defmodule Parking.Permits.Issuing.Issue.IssuePermit do
  @moduledoc "Issues a parking permit for a registration plate."
  use Cratis.Arc.Command, id: "issue-permit"

  authorize roles: ["clerk"]

  schema do
    field :id, Parking.Permits.Issuing.PermitId, key: true, required: true
    field :plate, :string, required: true, max_length: 10, matches: "\\S"
  end

  def handle(%__MODULE__{plate: plate}, _ctx),
    do: {:append, %Parking.Permits.Issuing.Issue.PermitIssued{plate: plate}}
end

defmodule Parking.Permits.Issuing.Issue.PermitIssued do
  use Cratis.Chronicle.Events.EventType, id: "permit-issued"
  schema do
    field :plate, :string
  end
end
```

- Callbacks run in order, each only if the previous passed: declarative field rules, `validate/2` (`:ok` or `{:error, results}`), `provide/2` (load data once: `:ok`, `{:ok, map}` merged into `ctx.provided`, or `{:error, results}`), then `handle/2`. Only `handle/2` is required. Build a result with `Cratis.Arc.Validation.error(message, [:member])`.
- Field options: `required`, `nullable`, `key`, `default`, `doc`, `min_length`, `max_length`, `email`, `matches`, `min`, `max`, `greater_than`, `less_than`. Types: `:string`, `:integer`, `:float`, `:boolean`, `:uuid`, `:date`, `:datetime`, `:map`, `{:list, type}`, a concept or a schema module.
- `handle/2` returns `{:append, event}`, `{:append, [events]}`, `{:append, events, response}` (a value the caller needs, such as a generated id), `{:ok, response}` (nothing recorded) or `{:error, results}`. Declare the response type with `response`.
- With no `authorize` or `allow_anonymous()` the command is open to everyone. Forms: `authorize roles: [...]`, `authorize :authenticated`, `authorize policy: :name`.
- `required: true` rejects `nil` and the empty string, not whitespace-only text. `matches: "\\S"` requires a non-whitespace character.
- Arc does not copy command fields or context `:metadata` into append causation. Keep secrets out of the events and responses you construct.
- Event type `id:` is required and is the stable identity; evolve with `cratis-chronicle-evolve-event` (where installed), never by renaming. Uniqueness: `unique :plate, message: "..."` or `unique_event_type()` on the event type (`cratis-chronicle-constrain-append`).
- Never call `Cratis.Chronicle.append*` in a command: it skips key, tenant and violation handling (analyzer rule ARCE0004). Return the events.

## Event source

- Exactly one `field ..., key: true` selects the event source; a concept key appends to its value.
- To target another entity, put `{other_id, event}` in the returned list.
- A bare event from a command without a key is refused with reason `frameworkFailure`.
- Events are appended in returned order, grouping consecutive events for the same source into one atomic append. Different sources are separate appends: a later group can fail after an earlier one succeeded. Keep each source's events together.
- A constraint or concurrency refusal reaches the caller as a validation result with reason `constraintViolation` (constraint name in `reasonDetail`) or `concurrencyViolation`, never as an exception.

## State view

```elixir
defmodule Parking.Permits.Issuing.Active.ActivePermit do
  use Cratis.Chronicle.ReadModels.ReadModel

  schema do
    field :id, :string
    field :plate, :string
  end

  @impl true
  def define(projection) do
    projection
    |> from(Parking.Permits.Issuing.Issue.PermitIssued, set: [id: :event_source_id, plate: :plate])
  end
end

defmodule Parking.Permits.Issuing.Active.ActivePermits do
  use Cratis.Arc.ReadModel, model: Parking.Permits.Issuing.Active.ActivePermit
  alias Parking.Permits.Issuing.Active.ActivePermit

  authorize roles: ["clerk"]

  observe :all_active_permits, watch: [ActivePermit] do
    Cratis.Chronicle.all(ActivePermit, ctx.chronicle)
  end
end
```

- The Chronicle read model is registered as a server-side projection and is updated asynchronously (`cratis-chronicle-project-view`). For a fold, use `use Cratis.Chronicle.Reducers.Reducer, model: M` with a `reduce/3` clause per event struct (`cratis-chronicle-reduce-state` where installed).
- `query :name, opts do ... end` is a snapshot; `observe :name, opts do ... end` keeps the screen current and needs `watch:` (Chronicle read models), `topics:` (`Cratis.Arc.Notifier`) or a `{module, target}` implementing `Cratis.Arc.Watch` (ARCE0003 warns otherwise). Options: `params: [id: :uuid]` (or `{type, optional: true}`), `many: false` for one item, `authorize`/`allow_anonymous` per query, `http_method: :get | :query`.
- A query function takes `(args, ctx)` and returns `{:ok, value}` or `{:error, results}`. Always pass `ctx.chronicle` to Chronicle reads; it carries the client and the caller's tenant namespace.
- `Cratis.Chronicle.all/2` returns every instance with no filter, sort or page. For a list the user filters, sorts, pages or watches, read the materialized collection with `Cratis.Arc.MongoDB` (`cratis-arc-connect-storage` where installed): the Chronicle read model module is the document, `watch: [Cratis.Arc.MongoDB.watch(Model)]` observes it, and Chronicle stays the only writer.
- Lists are paged and sorted in memory from the request's `page`, `pageSize` and sort parameters unless the function returns a `Cratis.Arc.Page` (`cratis-arc-page-query` where installed).
- `use Cratis.Arc.ReadModel` options: `model:` (required), `id:`, `consumes:` (events the view reads some other way, for the event model).

## Reactions

A reactor runs after the commit, at least once. A follow-up command goes through the Arc pipeline with `Cratis.Arc.execute/3`; returning a command from `handle/2` is not supported.

```elixir
defmodule Parking.Permits.Renewal.Schedule.ScheduleRenewalOnIssue do
  use Cratis.Chronicle.Reactors.Reactor, id: "schedule-renewal-on-issue"
  alias Cratis.Arc.{CommandResult, Principal}

  @impl true
  def handle(%Parking.Permits.Issuing.Issue.PermitIssued{}, ctx) do
    result =
      Cratis.Arc.execute(
        Parking.Arc,
        {Parking.Permits.Renewal.Schedule.ScheduleRenewal, %{"id" => ctx.event_source_id}},
        principal: Principal.new("renewal-scheduler", "Renewal scheduler", roles: ["scheduler"]),
        tenant: ctx.namespace,
        correlation_id: ctx.correlation_id
      )

    if CommandResult.success?(result), do: :ok, else: {:error, result}
  end
end
```

- The `{Module, wire_map}` form binds and validates the follow-up like a request. A struct is also accepted.
- System roles: pass an authenticated `Cratis.Arc.Principal.new(id, name, roles: [...])` per call. Without `principal:` the call is anonymous and a restricted command refuses it. Appended events record that principal as their identity.
- `tenant: ctx.namespace` keeps the follow-up in the namespace the trigger came from.
- `handle/2` returns `:ok`, `{:error, reason}` (fails that event source's partition until recovered) or `{:ok, event_or_events}` to append directly to the trigger's source.
- Pin `id:`. A defaulted id derives from the full module name, so a rename or move changes it, and a changed id is a new reactor that starts over from the first event.
- Replay control: `once_only: true` is never replayed; `once_only: [Event]` skips those handlers during replay; `handle_replay/2`, when defined, replaces `handle/2` for replayed events. `ctx.replaying?` tells which one.
- A new reactor catches up on all history and runs its follow-ups for every past event. Set `start_at_tail: true` when only new events should trigger; it affects only the first registration.
- Neither option stops redelivery after a failure. Make the follow-up idempotent: key it by the trigger and let a repeat succeed, or build an idempotency key from `ctx.delivery_id` (stable across redeliveries).
- Other options: `middleware:`, `batch_size:` (`max_events`, `max_bytes`, `max_delay_milliseconds`), `generation_delivery: :pinned`; `@observes` batch functions cannot return events.
- With `otp_app:` on the client the reactor is discovered; otherwise list it in `reactors:`.
- Outside input (a job, import or webhook) calls `Cratis.Arc.execute/3` the same way (`cratis-arc-invoke-command` where installed).

## Specifications

Specs run the real pipeline against Chronicle's in-memory kernel (`cratis-specifications-exercise-backend`). Arc's convention puts them beside the code as `for_<unit>/when_<behavior>/<and|with|without>_<condition>.exs`, with this in `mix.exs` and `ExUnit.start()` in `lib/test_helper.exs`:

```elixir
test_paths: ["lib"],
test_load_filters: [&(String.contains?(&1, "/for_") and not String.contains?(&1, "/given/"))],
```

If the project already keeps specs under `test/`, mirror the slice path there instead.

```elixir
defmodule Parking.Permits.Issuing.Issue.ForIssuePermit.WhenIssuing.WithABlankPlate do
  use Cratis.Arc.Test.CommandScenario,
    application: Parking.Arc,
    event_types: [Parking.Permits.Issuing.Issue.PermitIssued],
    lifecycle: :per_test

  alias Parking.Permits.Issuing.Issue.IssuePermit

  setup %{scenario: scenario, plate: plate} do
    command = {IssuePermit, %{"id" => Cratis.Arc.new_id(), "plate" => plate}}
    %{scenario: execute(scenario, command, as: principal("clerk", ["clerk"]))}
  end

  for {label, plate} <- [{"empty", ""}, {"whitespace-only", " \t"}] do
    @tag plate: plate
    test "refuses a #{label} plate without appending", %{scenario: s} do
      should_have_validation_errors(s, :plate)
      should_not_have_appended_any_events(s)
    end
  end
end
```

- Accepted outcome: `should_be_successful/1` and `should_have_appended(s, %PermitIssued{plate: "AB123"}, event_source_id: id)`; exactly once with `should_have_appended_exactly(s, [PermitIssued])`.
- Other expectations: `should_not_be_successful`, `should_not_be_authorized`, `should_have_exception/1,2`, `should_have_constraint_violation/1,2`, `should_have_concurrency_violation/1`, `should_respond_with/2`, `should_not_have_appended/2,3`. Matchers are a struct, an event module or a one-argument predicate; only events appended after `execute` count.
- Given history: `given_events(scenario, source_id, events)`, or a reusable context (`use Cratis.Arc.Test.Given` with `given/1`, applied with `given: [...]`), kept in `for_<unit>/given/*.exs` and loaded in the test helper with `Code.require_file/2`.
- `use` options: `lifecycle: :per_test` (write `setup`), `async: false`, `setup:`, plus Chronicle test options `event_types`, `reactors`, `reducers`, `constraints`.
- Read model: `use Cratis.Chronicle.Testing.ReadModelScenario, event_types: [...]`, `given_events/3`, `should_have_read_model(s, ActivePermit, id, %{plate: "AB123"})`. Projections are evaluated for a subset (no `join`, `children`, `from_every`); pass `reducers:` for reducer models.
- Reactor: `use Cratis.Chronicle.Testing.ReactorScenario, event_types: [...], reactors: [...]`, `append(s, source_id, event)`, then `should_have_appended/3` and `should_not_have_observer_failures/1`. For a follow-up through Arc, set `async: false` and call `Cratis.Arc.Test.configure(Parking.Arc, scenario.client)` in `setup_all` before appending, so the reactor's `Cratis.Arc.execute/3` reaches the test kernel.
- Queries: `use Cratis.Arc.Test.QueryScenario` with `should_return/2`, `should_return_items/2`, `should_return_nothing/1`. These work only for queries that do not read Chronicle read models (see Not supported).
- LiveView screens: `Phoenix.LiveViewTest` with `use Cratis.Arc.Test.Case, application: ..., configure: true` (not async; add the `lazy_html` test dependency).

## Client

Generate the TypeScript proxies from the compiled application (`cratis-arc-generate-proxies` where installed). Default: regenerate on every compile, colocated:

```elixir
compilers: Mix.compilers() ++ [:arc],
arc: [application: Parking.Arc, output: "lib", layout: :colocated]
```

- `mix arc.gen.proxies` runs the same from the command line (compiles first). Flags: `--application`, `--output`, `--layout namespace|colocated`, `--check`, `--no-remove-stale`; each falls back to `arc:` in `mix.exs`.
- Without both `application` and `output` in `arc:` the `:arc` compiler does nothing.
- Generated files start with `// @generated by Cratis`; output is deterministic, so commit them. Stale generated files are removed; files without the marker are never overwritten.
- Other layout: `layout: :namespace` (default) writes under `output` in folders mirroring the namespace.
- Frontend binding: `cratis-arc-react-bind-slice`. For a LiveView screen instead of React, `use Cratis.Arc.LiveView, application: Parking.Arc` gives `assign_observable/6`, `assign_query/6`, `assign_form/4`, `validate_form/3`, `submit_form/3` and `execute/3` in process, with no proxies.

## Gates

Run from the Mix project root.

| Phase | Command | Passes when |
| --- | --- | --- |
| Backend | `mix compile --warnings-as-errors` | No errors or warnings, including analyzer findings when `:arc_analyzer` is a compiler |
| Specifications | `mix test lib/parking/permits/issuing/issue` (the slice folder) | More than zero tests ran and all passed |
| Client, if generated | `mix arc.gen.proxies --check` | Exit 0: proxies on disk match the backend |
| Frontend, if separate | the package's lint, then its build or `tsc` type-check | No errors |

- Add `mix format --check-formatted` when the project checks formatting.
- The analyzer runs with `compilers: [:arc_analyzer] ++ Mix.compilers() ++ [:arc]`. Rules: ARCE0001 schema and `handle/2` without `use Cratis.Arc.Command`, ARCE0002 anonymous plus restricted (error), ARCE0003 `observe` without a source, ARCE0004 command appends itself, ARCE0005 duplicate route (error). Configure with `config :cratis_arc, :analyzer, rules: [{"ARCE0003", :off}], segments_to_skip: 1`; keep `segments_to_skip` equal to the application's.

## See it running

- `GET /.cratis/commands`, `/.cratis/queries` and `/.cratis/structure` list what the host exposes; `cratis arc commands list` and `cratis arc queries list` read them. Discovery routes require an authenticated caller by default: set `introspection: :anonymous` in development config (`config :parking, Parking.Arc, introspection: :anonymous`) or authenticate; `false` removes them.
- Event-model explorer at `/.cratis/event-model/`: add `:arc_event_model` to `compilers` with `arc: [application: Parking.Arc]`. It writes the model to `priv/cratis/event_model/`, which the explorer reads. It is served in development only unless `event_model: true`, and access follows `introspection`. The compiler warns about model gaps (a state change without events, an event no slice produces, a fact used before it is produced); `event_model_strict: true` in `arc:` makes them errors. `--warnings-as-errors` does not.
- Never combine `:arc_event_model` with an `output:` in `arc:`. The event-model compiler then writes into that folder instead of `priv`, the explorer finds nothing, and it deletes every other top-level file there (with `output: "lib"`, the app's own `lib/*.ex`). To have both, drop `:arc` and `output:` from `mix.exs` and run `mix arc.gen.proxies --output lib` (and `--check` in the gate).
- `cratis chronicle events get`/`tail`, `cratis chronicle observers list`/`show` and `cratis screenplay conform-namespace` read the running store and work unchanged. Check that the reactor appears as an observer of the intended event store and namespace.

## Not supported in this SDK

- Code against model (`cratis screenplay conform`): .NET only. Use `cratis screenplay conform-namespace` against the running store, plus the event-model compiler with `event_model_strict: true`.
- Command operations: none. Record the decision, then let a reactor make the outside call and record its outcome with a follow-up command.
- Publishing a command or query as an MCP tool: none. Call its HTTP route.
- A declarative "execute as system" marker: none. Pass a `Principal` with roles on each `Cratis.Arc.execute/3` (see Reactions).
- Returning commands from a reactor: none. Call `Cratis.Arc.execute/3` inside `handle/2`.
- A decision read that Arc holds until the append: `provide/2` reads are not re-checked at append time. Express the rule as a `unique` constraint where possible. Otherwise Chronicle's own decision reads (`cratis-chronicle-protect-decision`) have to append outside Arc's return path, losing key, tenant and violation mapping (ARCE0004); confirm that trade-off before using it.
- Pinned read models and Chronicle read-model queries in specs: the test kernel has no read-model query surface, so `Cratis.Chronicle.all/2` and `read_model/3` in a query or `provide/2` see nothing. Prove the projection with `ReadModelScenario`, keep data shaping in a plain function you can spec, and verify the query against a development kernel.
- Received facts in a reactor: reactors and reducers observe only the event log. Consume an inbox with a read model that names it with `event_sequence:` (`cratis-chronicle-publish-contract` where installed).
