<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/csharp.md -->
# C# for screens and interaction

## Contents

- Prerequisites
- Query performers
- Live query performers
- Performer gaps and refusals
- In-process APIs
- Not supported in this SDK

Screens, forms, the shell, design systems and strings are Screenplay language and need no C#. A C# project adds two things: query performer bodies that a Stage C# target realizes, and in-process APIs for a .NET tool or host that reads the model. The CLI is the default: `screenplay export <root> --format ui --output screens.json` for the source contract; `screenplay export <root> --screens --output model.esm.json` for ESM admission. Add `--scope <scope>` to either to select a module, nested feature or slice. Do not use `--screens` with UI export. Names in the examples are illustrative.

## Prerequisites

- **Performer bodies:** a model rendered by Stage's Cratis (C#) target. The model references no package; Stage compiles the body into the generated backend.
- **In-process APIs:** a .NET project with `dotnet add package Cratis.Screenplay`.

## Query performers

Declare the read first: return type, `by`, `filter`, `authorize` and a projection or reducer that builds the read model. Attach a `performer` only when that cannot express the result. The compiler reports `PLAY0270` (information, "performed by code") and leaves the query out of the executable model's queries; a `QueryPerformer` requirement carries its shape (read model, cardinality, delivery, `by`, filters, authorization) so a target can render it. The reference evaluator never runs the body; prove it in the rendered target.

````play excerpt
query LongestWaiting => Ticket[]
  filter queue String
  performer
    ```csharp
      return readModels
          .Where(ticket => ticket.Queue == queue)
          .OrderBy(ticket => ticket.OpenedAt)
          .Take(10);
      ```
````

Or put the same statements in a file next to the model; the file holds only the method body, not a class:

```play excerpt
query LongestWaiting => Ticket[]
  filter queue String
  performer
    file Queries/LongestWaiting.cs
```

What the body sees:

| Binding | Value |
|---|---|
| `readModels` | The declared read model's instances as `IEnumerable<T>`, loaded once per call. It is the only data the body reads. |
| Arguments | Each `by`/`filter` argument by its camelCase name (`queue`), and as a PascalCase property on `context.Arguments` (`context.Arguments.Queue`). |
| `context.Tenant` | The tenant, as `string`. |
| `context.Identity` | The caller, as `ClaimsPrincipal`. |
| `context.ReceivedAt` | When the query was received, as `DateTimeOffset`. |

- Return `T?` for a single or optional result, `IEnumerable<T>` for a collection.
- The body is synchronous C#. `System`, `System.Collections.Generic`, `System.IO`, `System.Linq`, `System.Net.Http`, `System.Threading` and `System.Threading.Tasks` are in scope.
- There is no command causation (`CausedBy`), no event `Occurred` and no cancellation member on `context`.
- `authorize` on the query still applies; Stage renders it as the query's policy before the body runs.

## Live query performers

For `=> observable T[]`, the body works on a stream instead of a snapshot:

````play excerpt
query QueueBoard => observable Ticket[]
  filter queue String
  performer
    ```csharp
      return readModels.Select(tickets => tickets
          .Where(ticket => ticket.Queue == queue)
          .OrderBy(ticket => ticket.OpenedAt));
      ```
````

- `readModels` is a `LiveReadModels<T>`: an `IObservable<IEnumerable<T>>` with no other members. It emits the current collection on subscribe, then the whole collection after each change. `System.Reactive.Linq` is in scope.
- Return `IObservable<IEnumerable<T>>`. Each emission is the complete result, never a delta, and consecutive emissions may be equal.
- The host subscribes once per client subscription and disposes on unsubscribe, disconnect or shutdown. `context` is captured once per subscription, so `context.ReceivedAt` does not advance. `OnError` or `OnCompleted` ends the subscription; nothing resubscribes.
- A projection or reducer in the model must build the read model; otherwise the target cannot observe it and renders a gap.
- Only collections can be live performers. For a live single read, declare `observable T optional` keyed by the read model's identifier, without a performer.

## Performer gaps and refusals

| Signal | Cause | Fix |
|---|---|---|
| `PLAY0810` (compiler error) | A performer query's `by` or `filter` takes its value `from $context` or `from $identity`. | Make it a caller-supplied argument, use a bound query with a caller-sourced `by` key (the only way to take `$identity`), or read `context.Tenant`/`context.Identity` in the body. |
| `STAGE-IMPL-LANGUAGE` (error) | The performer has bodies, but none in `csharp`. | Add a `csharp` body. No other language falls back or stubs. |
| `STAGE-IMPL-006` (warning) | The attachment is missing, changed or hash-invalid; the body does not compile; an argument is named `readModels` or `context`; or a live read model has no projection or reducer. | Repair the attachment, body or model and re-render. |
| `STAGE-ESM-007` (error) | The query has a code-implemented policy, a composite `by` key, an unresolved argument type, an observable single result, or a required argument after an optional one. | Change the query's declaration. |

On `STAGE-IMPL-006` the plan still produces a compilable method that throws `NotImplementedException` ("Query '<name>' (requirement <id>) is not runnable: <reason>"), the outcome is partial, and a `STAGE-NOT-RUNNABLE.md` lists the gap. Treat that query as undelivered. Don't hand-write a replacement for a generated performer; fix the source or report the gap.

## In-process APIs

Use these when a .NET tool, test or host must read the model itself rather than calling the CLI. Read [csharp-host-api.md](csharp-host-api.md) for setup, examples and gotchas.

To gate the model rather than export its screens, use `cratis-screenplay-accept-model`.

```csharp
using System.IO;
using Cratis.Screenplay.Ui;
using Cratis.Screenplay.Workspaces;

if (args.Length != 2) return 2;
var opened = ScreenplayModelRoot.Open(args[0]);
if (!opened.Success) return 1;
File.WriteAllBytes(args[1], UiContractJson.Write(UiContractBuilder.For(opened.Workspace!)));
return 0;
```

**Common mistakes:** Do not treat a UI contract as proof of executable screen admission, or a folder's compiled syntax as a workspace with persisted identities.

| API | Use it to |
|---|---|
| `ScreenplayModelRoot.Open` / `PlayFileCompiler.CompileFolder` | Load a model root as a workspace, or compile a folder to syntax. |
| `UiContractBuilder.For` / `.Select` | Build the `screenplay-ui/1` contract, optionally narrowed to a module, nested feature or slice. |
| `UiContractJson.Write` / `.Read` | Write the contract as deterministic JSON, or read one back. |
| `ExecutableScreens.Admit` | Admit screens into the executable model, or get the refusals. |
| `ScreenActionSubjects.Resolve` | Get each action's effective subject and inputs. |
| `DesignSystemResolver.SelectTheme` / `.SelectMode` / `.Resolve` | Flatten a profile's theme and mode into tokens and component parts. |
| `UiProfileShellBinder.Bind` | Check profile shells against the blueprints a host has installed. |
| `StringsFile` / `StringsFiles` | Find, parse and write `.strings` files. |
| `StringsValue.Parse` / `StringsEntry.Parts` | Split a value into ordered `StringsText` and `StringsPlaceholder` parts; throws `InvalidStringsValue` with a `Position`. `StringsFile.Parse` keeps values verbatim. |

## Not supported in this SDK

- **Web query lookup form.** It is a component of the generated web frontend, not of the C# backend; there is no C# code to write for it. Stage composes it into its default screen for a snapshot `T optional` query keyed `by` a text or UUID argument.
- **Resolving blueprint screen templates in `Cratis.Screenplay`.** The source contract carries authored references, not a resolved chain. Use the Scene engine against the host's installed catalogue; see Build the UI contract in the host API reference.
- **Performer bodies in other languages** (SQL and others). The C# target refuses them with `STAGE-IMPL-LANGUAGE`; write the body in `csharp`.
- **Live performers that return one item or an optional item.** Use a declarative keyed `observable T optional` query or a live collection performer.
