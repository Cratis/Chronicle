<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/csharp.md -->
# Deliver a slice in a .NET application

- [`csharp-structure.md`](csharp-structure.md) — read when laying out a slice: setup, layout, event source, deciding and serving.
- [`csharp-reactions.md`](csharp-reactions.md) — read when a slice reacts to events: returning commands, draining a to-do list, time and translation.
- [`csharp-verify.md`](csharp-verify.md) — read when writing the specifications, gates or inspecting a slice.

## Common mistakes

- A plain concept property does not identify an event stream by convention.
- Do not select several competing identities; resolve the append target explicitly.

## Not supported in this SDK

Every capability in the skill's catalog is available in C#. Two return shapes are refused:

- A reactor cannot return a bare command synchronously. Return `Task<TCommand>` or a `CommandInvocation`.
- A reactor cannot return `CompleteStream` in a collection with events or commands. Return it on its own.
