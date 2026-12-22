<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/references/elixir.md -->
# Trace existing behavior in an Elixir application

## Recover the model from code

- **Compile-time documents.** With the `:arc_event_model` compiler added to the project's `compilers` and the Arc application named under `arc: [application: ...]`, compiling writes `priv/cratis/event_model/`: a `catalog.json` listing the documents (the application, one per module and one per feature), and for each a board model (`*.model.json`) and its Screenplay source (`*.screenplay`).
- What it reads: a command's events from the event types the compiled module builds, a reactor's handled events from the `%Event{}` pattern of its `handle/2` clauses and its emitted events the same way as a command's, and the events each reducer and projection lists.
- **Event-model explorer.** `Cratis.Arc.Plug` serves it at `/.cratis/event-model/`; the application's `event_model` option defaults to `false`; opt in with `event_model: true` in `config/dev.exs`. `:auto` is rejected. Wiring and access rules are in `cratis-arc-host-application` (profile `cratis/application`).

Reading an existing `priv/cratis/event_model/` is read-only; compiling the project is not. Treat both as **inferred from inspection**.

## Not supported in this SDK

- `cratis screenplay generate` and `cratis screenplay conform` read only .NET code. Use the compile-time documents as the recovered candidate and trace the journeys by reading the code.
