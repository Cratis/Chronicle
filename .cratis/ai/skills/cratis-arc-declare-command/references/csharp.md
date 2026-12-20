<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/csharp.md -->
# C#: declare a model-bound Arc command

- [`csharp-handle.md`](csharp-handle.md) — read when writing the command and its Handle method: the prerequisite package, dependencies, Provide and server-generated values.
- [`csharp-return.md`](csharp-return.md) — read when choosing what Handle returns or consuming a returned value on the server.
- [`csharp-state.md`](csharp-state.md) — read when a read model is a parameter (current state), its key and lookups, or when binding command input.
- [`csharp-state-failures.md`](csharp-state-failures.md) — read when a command is refused because the state or a dependency could not be loaded.
- [`csharp-pipeline.md`](csharp-pipeline.md) — read when setting the route, using the command context, adding policy gates and pipeline extensions, or reading analyzers.
- [`csharp-chronicle.md`](csharp-chronicle.md) — read when the command appends Chronicle events.

## Common mistakes

- Putting a service in the command payload instead of injecting it into `Handle`.
- Adding a second `Handle` overload instead of choosing one handler.

## Not supported in this SDK

- No separate handler class for a model-bound command: the handler is the command's own `Handle`.
- No multi-command batch API: nothing submits several commands as one atomic unit. Declare one command for the whole decision and return all its events and operations. With Chronicle, a command executed inside another command's `Handle` shares the outer transaction (see [Chronicle commands](csharp-chronicle.md)); that is nesting, not a batch.
- No schema-first descriptor alternative to a model-bound command: declare the input and response as CLR types, or retain MVC binding for an existing controller API.
