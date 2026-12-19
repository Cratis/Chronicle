---
applyTo: "**/for_*/**/*.exs, **/when_*/**/*.exs, **/mix.exs, **/test_helper.exs"
paths:
  - "**/mix.exs"
  - "**/test_helper.exs"
  - "**/for_*/**/*.exs"
  - "**/when_*/**/*.exs"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/specs.elixir.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Elixir specs

- Use ExUnit. Call pure functions directly; drive commands and queries through `Cratis.Arc.Test` and events, reducers and reactors through `Cratis.Chronicle.Testing.Case`, asserting with the scenario's `should_*` functions, so the real pipeline runs.
- Name the spec folder for the unit in `snake_case` (`for_book_room`) and the spec module after its path (`Rooms.Booking.ForBookRoom.WhenBooking.WithAFreeSlot`), so it never clashes with the module it specs and is never called `...Test`.
- In a `for_*`/`when_*` suite, name each case `test "should ..."`, one expectation each, and put one scenario in one file; do not group unrelated scenarios with `describe`. Never put `when` in a file name or a non-`when_` folder (`and_the_store_is_down.exs`, not `when_the_store_is_down.exs`, under `when_adding/`).
- Build fresh state in `setup`; keep `setup_all` for immutable inputs, since shared mutable state leaks between cases.
- Mix runs only files matching `test_load_filters` (by default `*_test.exs`) and merely warns about the rest. When specs are `for_*` scripts, add a load filter that matches them, keep `given/` in `test_ignore_filters` and out of the load filter, and load each given one way only (`Code.require_file` from the spec, or one sorted loader in the helper). Specs under `lib/` also need `lib` in `test_paths`, `lib/test_helper.exs` and their `.exs` files in the formatter inputs. Compile `test/support` only in `:test`.
- Keep existing paths and load filters, including `*_test.exs`, until a discovery migration is complete; then account for every previously discovered case.
- Use sibling `describe` blocks with named setups for variants (ExUnit rejects nested `describe`) and a new file when setup diverges.
- For Phoenix, render components with `render_component/2`; use `live/2` only when the behavior needs a mounted view.
- Put a fixture that must compile (a `Case` module, a fake) in `test/support/*.ex`, which only `:test` compiles; a spec itself is an `.exs` script, so a release never contains it.
- Confirm a scoped `mix test` reports a nonzero case count before trusting a green run.

Mechanism: `cratis-specifications-exercise-backend`.
