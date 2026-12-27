<!-- cratis-ai-managed: skills/cratis-code-review/references/elixir.md -->
# Elixir review checklist

Use for OTP applications with Arc or Chronicle. Consume authorized `mix format --check-formatted`, `mix compile --warnings-as-errors` and `mix test` results for the changed apps; confirm that `:arc_analyzer` is configured when relying on its findings. Names are illustrative.

## Application architecture

- **Commands:** declare `use Cratis.Arc.Command`, one `key: true` field when targeting an existing Chronicle source, and `handle/2`. Put prerequisite reads in `provide/2`, after authorization and validation; use `ctx.provided` in the decision. Return the event instead of appending from a normal Arc handler; verify an explicit `{:append, {source_id, event}}` override targets the intended source.
- **Queries:** declare `use Cratis.Arc.ReadModel` and `query :name do ... end` or `observe :name do ... end`. An observable query needs `watch:` for Chronicle read-model changes or `topics:` for explicit notifications. For large collections page at the provider and return `Cratis.Arc.Page` with the authorized total; don't load an entire collection for one page.
- **Tenancy:** resolving a tenant selects a namespace but does not enforce tenant presence or membership. Require application or host authorization for those checks, including subscription access. `Cratis.Arc.Notifier` is node-local; use application fan-out such as `Phoenix.PubSub` for cross-node notifications.

## Idiom and structure

- **Reads:** a list the user filters, sorts, pages or watches is read from the materialized collection with `Cratis.Arc.MongoDB`, not `Cratis.Chronicle.all/2`, which returns every instance. A projection is read-only here (`mix arc.read_model_writes`): Chronicle is the only writer, and a command that must see its own write reads the event stream.
- **Failure:** a read that fails must not widen what the caller sees. Flag `else _ -> default`, `rescue _ -> default` and `Map.get(m, k) || default` on data the code owns; match the key and return `{:error, _}` for a real failure. A `with ... else` holds only tagged results, with the decision made outside it.
- **Commands:** one command per outcome and one append per decision. Two commands run from one form can leave the first applied; flag a drawer or handler that runs a second command after the first succeeded, and prefer one command that returns both events.
- **Atoms and config:** no `String.to_atom/1` on input (map an allowlist); the owning application reads its own `Application.get_env`, not another app's. Development defaults (credentials, seeders, mock ids, dev-only modules) belong in a development-only configuration, never in `runtime.exs` for every environment.
- **Structure:** a private module is enforced by Boundary and a spec, not by convention; a slice keeps its command, events and specs together; markup is a `.html.heex`, never inline `~H`; a template has a story.
- **Cost:** a LiveView that observes a long or busy list uses `stream_observable`; a function that reads a whole collection to find one row is a defect once the collection grows; an observer that reads the whole event log from the start on every change is one too.

## Analyzer catalog

- **`ARCE0001` warning:** a schema and `handle/2` without `use Cratis.Arc.Command` can be missed by discovery.
- **`ARCE0002` error:** a command or query cannot be both anonymous and restricted.
- **`ARCE0003` warning:** `observe` without `watch:` or `topics:` will not deliver changes; give it a trigger or use `query`.
- **`ARCE0004` warning:** a direct Chronicle append in an Arc command bypasses the intended response path; return events.
- **`ARCE0005` error:** two commands or queries resolve to the same route; make the public routes distinct.
- **Coverage:** the analyzer sees declarations and reported calls, not arbitrary calls hidden in helpers or the value a handler returns. Verify actual routing and result shape in the review.
- **Suppression:** `@arc_analyzer ignore: ["ARCE0001"]` on a module switches a rule off for it. Treat each one as a suppression that needs a stated reason. Warnings fail the build only under `mix compile --warnings-as-errors`.

## Decision safety

- **Decision safety:** for direct Chronicle work, carry an expected tail with `ConcurrencyScope.for_event_source/2` and the `:concurrency_scope` append option, or for a protected read use `Cratis.Chronicle.decide` with `DecisionReads.get` inside it. On conflict take a fresh decision, not a fresh tail attached to the same stale event. Verify Arc's own pipeline behavior separately from a direct Chronicle unit of work.
- **Observation:** exercise re-delivery of reactor work before relying on an external side effect. For views, allow for asynchronous projection catch-up; a read right after a successful command need not see its event yet.

## Specifications

- **Pipeline assertions:** use `Cratis.Arc.Test.CommandScenario` or `Cratis.Arc.Test.Case`. For example, use `Cratis.Arc.Test.assert_invalid(result, :depot_id)` for a refused reassignment and `refute_appended` for its event. Where multiple rules share the member, inspect the specific validation reason or constraint detail as well.
- **Not supported in this SDK:** no chain of tenant resolvers; configure one resolver or implement resolution ordering in a custom resolver. No built-in connection or subscription caps; enforce them at the host or edge when needed.
- **Test fidelity:** the in-memory Chronicle test kernel has no read-model query surface. Use it for command append, constraint and concurrency specs, but get real kernel evidence for Chronicle-backed query, projection and LiveView list behavior.
