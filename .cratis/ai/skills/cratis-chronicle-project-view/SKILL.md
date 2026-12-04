---
name: cratis-chronicle-project-view
description: Use when projecting events into a keyed view with declarative field mappings, counters, removal or graph relationships. Not for calculations that require a custom fold (use cratis-chronicle-reduce-state).
compatibility: A supported application client and access to the intended kernel.
---
<!-- cratis-ai-managed: skills/cratis-chronicle-project-view/SKILL.md -->

# Choose the key before mapping the fields

Choose the instance key and which event creates, changes or removes that instance. Start with a model-bound mapping. Choose a builder when the SDK cannot express the required join, nested child or explicit key on the model. A projection ID already in use is a deployed identity. Preserve it when changing declaration style.

- C# (`.csproj`): [map a C# view and check instance identity](references/csharp.md).
- Node server (`package.json`): [map fields on the Node model](references/typescript.md).
- Kotlin (`.kt`): [map the Kotlin model](references/kotlin.md).
- Java (`.java`): [declare the Java model mapping](references/java.md).
- Go (`go.mod`): [bind and register the Go projection](references/go.md).
- Elixir (`mix.exs`): [map the Elixir read model](references/elixir.md).
- Python has no released application client: [read the view through its owner](references/python.md).

Read by key before the first event, after creation and after a replay. Use at least two keys: correct fields stored under one constant key are still wrong. A join needs a matching key, not just matching property names. Treat removal and a missing result explicitly. Choose a graph projection for traversable relationships: use the native [C#](references/csharp.md#graph-projections), [Node](references/typescript.md#graph-projections), [Kotlin](references/kotlin.md#graph-projections), [Java](references/java.md#graph-projections), [Go](references/go.md#graph-projections), or [Elixir](references/elixir.md#graph-projections) route. From Python, query the service that owns the graph. A stored view may lag; a passive inline read is not proof the stored view is current.
