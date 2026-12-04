---
applyTo: "**/for_*/**/*.exs, **/when_*/**/*.exs, **/mix.exs, **/test_helper.exs"
paths:
  - "**/mix.exs"
  - "**/test_helper.exs"
  - "**/for_*/**/*.exs"
  - "**/when_*/**/*.exs"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/specs.elixir.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Elixir specs

Use ExUnit. Call pure functions directly; exercise Arc command pipelines through `Cratis.Arc.Test` and Chronicle scenarios through `Cratis.Chronicle.Testing.Case`. Do not infer external delivery from an in-memory test. Build fresh state in `setup`; reserve `setup_all` for immutable inputs.

Follow the repository's discovery layout. Released Arc and Chronicle clients discover both `test/**/*_test.exs` and scripts in `test/**/for_*/` via `test_load_filters`; exclude `given/` via `test_ignore_filters` and load those contexts explicitly. Compile `test/support` only in `:test`. If a project colocates scripts under `lib/`, include `lib` in `test_paths`, start ExUnit from `lib/test_helper.exs`, and add a `test_load_filters` entry matching `lib/**/for_*/**/*.exs` even without the `_test.exs` suffix. Keep `given/` excluded. Preserve existing paths and load filters, including the usual `*_test.exs` match, until migration is complete. Verify a real scoped `mix test` discovers cases, then account for the full suite after a discovery change.

For Phoenix use `Phoenix.LiveViewTest.render_component/2` for component rendering and `Phoenix.LiveViewTest.live/2` when behavior depends on a mounted view.
