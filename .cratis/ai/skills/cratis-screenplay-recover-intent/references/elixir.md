<!-- cratis-ai-managed: skills/cratis-screenplay-recover-intent/references/elixir.md -->
# Recover intent: Elixir reference

The default path is language-neutral. Write the candidate as `.play` source and use the `screenplay` tool, `cratis screenplay conform-namespace` and the Stage sandbox as the skill describes.

## Source-derived evidence

- Add `:arc_event_model` to the project's compilers (`compilers: Mix.compilers() ++ [:arc_event_model]`) and name the Arc application under `arc: [application: ...]` in `mix.exs`. The compiler writes `priv/cratis/event_model/`: a `catalog.json` and, for the application, each module and each feature, a board model (`*.model.json`) and its Screenplay source (`*.screenplay`).
- Set `output:` in the project's `arc:` options to write somewhere else. Use a dedicated generated-output directory: generation removes stale files there.
- A command becomes a state change with the events it builds, a read model, reducer or projection a state view with the events it consumes, and a reactor-only slice an automation.
- `segments_to_skip:` on the Arc application strips namespace segments before grouping modules, features and slices; the generator's grouping is not a recovery decision.
- Display names come from the declared `id:` and are PascalCase by default. A command or read model without an ID uses its last module segment; without a reactor ID, the reactor likewise uses its last module segment.
- `display_names: :kebab_case` on the Arc application shows dashed lowercase names; `:as_declared` preserves IDs verbatim. Use `display_names: fn id -> ... end` when the application needs its own display-name mapping. These options also affect `/.cratis/structure`; they do not change IDs.
- A command that builds its events in another module shows only the events it builds itself, so a missing event there is not evidence of absence.
- The compiler warns about gaps such as an event no slice produces; `event_model_strict: true` in the `arc:` options makes them errors.
- With `Cratis.Arc.Plug` mounted, the running application serves the explorer at `/.cratis/event-model/` and each document's source at `/.cratis/event-model/documents/{project}/{document}/source`. It is served in development; elsewhere only with `event_model: true`, and readable as the application's `introspection` option allows.
- The `screenplay` tool compiles only `.play` files. Copy a document's source into a `.play` file in a scratch folder, compile it, then compare it with the candidate. Treat it as evidence, never owner acceptance.

## Not supported in this SDK

- **Code conformance (`cratis screenplay conform`) and Arc draft diagnostics:** they read .NET source only. Compare the candidate with the code by review.
- **Observation comparison library:** C#-only. Use `cratis screenplay conform-namespace` against the stored events instead.
