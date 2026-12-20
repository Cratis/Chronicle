---
name: cratis-event-model-diagram
description: Use when drawing, updating or checking a Mermaid `eventmodeling` diagram that shows an already-decided Cratis event model or code flow beside the code. Not for designing slices, events, read models or their behavior (use cratis-modeling-design-event-model).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-event-model-diagram/SKILL.md -->

# Event model diagrams

## Contents

- What the diagram shows
- Choose the source
- How Mermaid draws it
- Default path
- Capability catalog
- Verify

Draw an already-decided event model as a Mermaid `eventmodeling` diagram that lives beside the code and changes in the same change as the behavior it shows. The diagram is a view: it never decides vocabulary, stream boundaries or behavior, and it never changes the model it shows. Example names are illustrative.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.
This diagram task has no SDK-specific mechanics or language references.

## What the diagram shows

Mermaid's native `eventmodeling` diagram type lays a flow out left to right on three base lanes. A lane appears only when a frame uses it:

| Lane | Frame types | What a frame stands for |
| --- | --- | --- |
| UI/Automation | `ui`, `pcr` | the screen a person uses (the actor when the model names no screen); a reactor, automation or translation adapter |
| Command/Read Model | `cmd`, `rmo` | a command; a read model a query serves |
| Events | `evt` | an event type, using a mapped name only if its source name cannot be parsed |

Each line is a frame and each arrow is information flowing from one frame to a later one. The grammar has no shape for the rules a command enforces, so those go in a Command rules table under the diagram.

Keep one diagram per module or feature beside its code; a system overview at the source root shows only cross-module flows. For portable Markdown, use a `mermaid` fence with an `eventmodeling` header. On the Cratis documentation site, an `eventmodeling` fence supplies that header for you; omit it inside that fence.

## Choose the source

| Situation | Source of the diagram |
| --- | --- |
| An accepted Screenplay model covers the scope | Its `StateChange`, `StateView`, `Automation` and `Translate` slices. |
| The model lives in Cratis Studio | Draft from the matching Mermaid export in the catalog; the board is the source of truth. |
| A code-first repository with no accepted model | The code: commands, events, read models behind queries, reactors and translation adapters. |
| The repository uses Screenplay but the model is missing or not accepted | Nothing yet. Settle the model with its owner before drawing, because a diagram drawn from code would silently become the model. |

Treat Studio's `.mmd` as a draft. Even after a successful export, reconcile every arrow with the board: move sources before their consumers or redraw the flow. Namespaced frames can also turn a command's second output into an apparent consequence of its first. For a module diagram, use feature exports or remove feature prefixes, then recheck all arrows.

When code disagrees with an accepted model, draw the model and report drift separately (`cratis-modeling-trace-existing-behavior` compares code with a model). Never edit the model to match a diagram. If the task is only to view or share the model, use a board or explorer from the catalog instead of maintaining a second artifact. Stage runs supported behavior in an application sandbox; its runnable UI is not an event-model board.

## How Mermaid draws it

- **Position.** Frames go left to right in declaration order. Frame numbers only label frames for `->>` references; numbering never reorders the timeline.
- **`tf` infers one arrow** from the nearest earlier-declared frame in a *different* lane. Several `tf evt` frames after a `cmd` therefore each get an arrow from that command, a `tf rmo` after an event is fed by it, and a `tf ui` after a read model shows it. The first frame never gets one.
- **`rf` infers no arrow.** Use it to start an independent flow.
- **`->>` lists sources explicitly.** A `tf` frame with sources gets one arrow per matching earlier frame and no inferred arrow. The syntax also accepts `rf` with sources, but use `tf` for connections so the arrows survive different publishing renderers.
- **Some mistakes fail silently.** A `->>` to a frame declared later, to a number that no frame has, or written with other digits (`1` for frame `01`) draws no arrow and raises no rendering error, but still suppresses a `tf` frame's inferred arrow. An unmatched `[[DataName]]` contributes no data. Syntax errors and duplicate frame numbers stop the render.
- **Namespaces add lanes.** `Module.Name` (exactly one dot) puts the frame in its own lane labelled `UI/A: Module`, `C/RM: Module` or `Stream: Module` and shows only `Name` in the box. Every namespaced frame gets a separate lane, even within one module, so a namespaced `tf` frame links from the frame declared just before it. A name with two or more dots is not namespaced: it stays in the plain lane and shows the full dotted name.
- **Render and validator checks differ.** The language validator accepts explicit sources only as `cmd` ← `ui` or `pcr`, `evt` ← `cmd`, `rmo` ← `evt`, `pcr` ← `rmo` and `ui` ← `rmo`. There is no event-to-processor exception: explicit event fan-in, including Studio's export, renders but fails that validator. If it must pass, draw one branch per event with `rf evt` followed by `tf pcr` of the same processor.

## Default path

1. Choose the source and list its behaviors as state change, state view, automation or translation. Use exact source names where they parse. For names Mermaid rejects, use unique ASCII aliases and map each to its exact source name in prose; do not rename the model or code.
2. Order the behaviors by causality, putting each read model after the events it projects. Take each behavior's frames from the [frame patterns](references/frame-patterns.md).
3. Write the diagram with the short keywords, two-digit frame numbers in story order and a `%%` comment above each behavior:

   ```mermaid
   eventmodeling
   %% -- State change: RequestPermit --
   rf 01 ui PermitScreen
   tf 02 cmd RequestPermit
   tf 03 evt PermitRequested
   %% -- State view: PendingPermits --
   tf 04 rmo PendingPermits ->> 03
   tf 05 ui ApprovalScreen
   ```

   It renders three lanes and the arrows 01→02→03→04→05.
4. Under the diagram, add a `## Command rules` section: a table with **Command**, **Rules** and **Emits / result**, saying in plain language what validation, value invariants, constraints, concurrency guards, authorization and no-op or diff behavior each command has. Include commands that emit no event.
5. Render it where readers will see it. If Mermaid cannot detect the diagram type, check the fence and header first; if correct, use a renderer that supports `eventmodeling` rather than changing the diagram type.
6. Reconcile the full scope against the source even if the render succeeded. For an existing code-first diagram, also walk behavior commits in the module's folders since the last commit touching the diagram (`git log --reverse <baseline>..HEAD -- <module folders>`), oldest first. If there is no such commit, skip the history walk, not the full reconciliation.

## Capability catalog

A frame line is `tf|rf <number> <type> <Name>`, then optional `->> <number>` sources, then an optional `[[DataName]]`, then optional inline data. Use brace data for visible payloads.

| Construct | Behavior | Use when |
| --- | --- | --- |
| `eventmodeling` | Diagram header; only front matter, an `%%{init}%%` directive or `%%` comments may precede it | Always |
| `tf` (also `timeframe`) | Frame with an inferred arrow if no explicit sources are listed and an earlier frame is in a different lane | Each step that continues a flow |
| `rf` (also `resetframe`) | Frame with no inferred arrow | The start of an independent flow |
| Frame number | 1–3 digits, unique in the diagram; a duplicate stops the render | Two digits in story order; references repeat the exact digits |
| `ui` | UI/Automation lane | A screen, or the actor when no screen is modeled |
| `pcr` (also `processor`) | UI/Automation lane | A reactor, automation or translation adapter |
| `cmd` (also `command`) | Command/Read Model lane | A command |
| `rmo` (also `readmodel`) | Command/Read Model lane | A read model |
| `evt` (also `event`) | Events lane | An event type |
| Name | Each dot-separated segment uses ASCII letters, digits and `_`, starts with a letter or `_`, and cannot be a reserved word such as `event` or `cmd` | Preserve the source name when legal; otherwise map an alias (e.g. `Cafe` → `Café`) |
| `Module.Name` | Own lane per frame; the box shows `Name` | A fact from outside the module; frames in the system overview |
| `->> <number>` (repeatable) | Explicit arrows from earlier matching frames | A read model fed by events or a later consumer of a read model; event fan-in only if validator compliance is not required |
| `data DataName { … }` | Defines a named block; `{` ends its line and `}` stands on its own line | Multiline values or values shared by frames |
| `[[DataName]]` | Shows the matching block's lines in the frame instead of inline data | Display a named data block |
| Inline `{ … }` | Shows the text in the box; leave a space before `}` because the renderer drops the preceding character | Short, single-line example values |
| Inline `"…"` | Parses, but the renderer extracts braces, not quoted text as such | Avoid; use brace data for visible values |
| Inline `'…'` | Same as double quotes | Avoid; use brace data for visible values |
| `%% text` | Comment | Section headers, passive markers |
| `// text` | Line comment | Prefer `%%` for Mermaid comments |
| `/* … */` | Block comment | Prefer `%%` for Mermaid comments |
| `note <number> { … }` | Frame note parsed; not drawn | Omit; write prose in Markdown |
| `entity <Name>` | Entity declaration for `gwt`; not drawn | Omit for diagrams |
| `gwt <number> given <type> <Name>… [when <type> <Name>…] then <type> <Name>…` | Scenario attached to a frame; parsed but not drawn | Omit; put command outcomes in the Command rules table |
| `title` in the diagram body | Parse error | Use a Markdown heading |
| `accTitle:` in the diagram body | Parse error | Describe the diagram in Markdown |
| `accDescr:` or `accDescr { … }` in the diagram body | Parse error | Describe the diagram in Markdown |
| Front matter `title:` | Accepted; not drawn | Use a Markdown heading for visible text |
| Front matter `config:` | Sets Mermaid configuration for this diagram | Theme or layout overrides |
| `%%{init: …}%%` | Alternative configuration directive | Only when the host expects directives instead of front matter |
| `eventmodeling.padding` | Sets space around the diagram | Adjust to suit the page layout |
| `eventmodeling.useMaxWidth` | Controls scaling to fit the available width | Disable only when the page should preserve the diagram's own width |
| `eventmodeling.rowHeight` | Accepted; no effect | Omit |

Optional data tags are backtick-delimited and go before inline or block data. Mermaid parses them but the diagram renderer treats the contents as text. Omit tags when drawing a diagram.

| Tag | Data it labels |
| --- | --- |
| `json` | JSON |
| `jsobj` | JavaScript object |
| `figma` | Figma reference |
| `salt` | Salt wireframe |
| `uri` | URI |
| `md` | Markdown |
| `html` | HTML |
| `text` | Plain text |

Under Mermaid's `themeVariables`, override only the colors the site needs:

| Variable | What it changes |
| --- | --- |
| `emUiFill` | UI frame interior |
| `emUiStroke` | UI frame border |
| `emCommandFill` | Command frame interior |
| `emCommandStroke` | Command frame border |
| `emEventFill` | Event frame interior |
| `emEventStroke` | Event frame border |
| `emReadModelFill` | Read model frame interior |
| `emReadModelStroke` | Read model frame border |
| `emProcessorFill` | Processor frame interior |
| `emProcessorStroke` | Processor frame border |
| `emRelationStroke` | Arrow line |
| `emArrowhead` | Arrow tip |
| `emSwimlaneBackgroundOdd` | Alternating lane background |
| `emSwimlaneBackgroundStroke` | Lane border |

| Product operation | What and when |
| --- | --- |
| Studio **Project options → Export → Mermaid** | Draft the whole board as `.mmd`, with `Module.Name` frames; reduce to cross-module links for an overview. |
| Studio **Export module to Mermaid** | Draft one module, with `Feature.Name` frames; check the lane changes before keeping it beside code. |
| Studio **Export feature to Mermaid** | Draft a feature and its subfeatures without prefixes; choose for a feature-local diagram. |
| Screenplay VS Code extension board | View a `.play` model while editing; no Mermaid artifact needed. |
| Screenplay MCP `visualize-model` | View the model in a host that supports MCP Apps; no Mermaid artifact needed. |
| Studio Viewer | View a public `.play` file read-only without signing in via `https://view.cratis.studio/?url=` plus the URL-encoded file address. Share only a public-safe file; check what the Viewer reports it could not draw. |
| Studio **Project options → Export → Share snapshot link** | Create a frozen, read-only link. Anyone with the link can view without signing in; share only with approval and copy the URL before closing the dialog. |
| Snapshot **What to share** | Choose **The whole board** for full context or one feature to limit disclosure or fit the size limit. |
| Snapshot **Link works for** | Choose 1, 7, 30 or 90 days to expire automatically, or **Until revoked** to withdraw manually. |
| Snapshot **Shared snapshots → Revoke** | Disable a link when no longer needed. A revoked link cannot be restored; create a new snapshot to share again. |
| `cratis view [PATH]` | View a .NET project in a loopback browser explorer without running the app or generating a diagram file. Use the project's .NET SDK with dependencies restored; pass the project file or a folder with exactly one. It reads embedded Screenplay from built output or derives a draft in memory from source; inspect conversion diagnostics. Stop with Ctrl+C. |
| `cratis view --from-source` | Derive the view from source when embedded output is stale or not the intended input. |
| `cratis view --configuration <CONFIGURATION>` | Select a different build configuration for the embedded view. |
| `cratis view --framework <FRAMEWORK>` | Select a different target framework for a multi-targeted project. |
| `cratis view --port <PORT>` | Select a particular local port when needed. |
| `cratis view --no-browser` | Print the URL without opening a browser; choose when opening it manually. |
| Stage (`cratis run`) | Try admitted commands and queries in a disposable sandbox with a runnable UI; choose to exercise behavior, not to view or publish an event-model diagram. |

## Verify

- The diagram renders where readers see it, with no error banner.
- Every behavior from the source appears, with the type the source gives it; drift is reported separately.
- Every frame uses the exact source name or an explicitly mapped Mermaid alias.
- Every arrow the source implies is drawn, no arrow implies an invented link, and every `->>` number matches a frame declared earlier.
- Independent flows start with `rf`; non-event triggers are named in prose. For a plain-lane command, consecutive `tf evt` frames show its direct outputs.
- A passive read model, which no screen shows, has no `ui` frame.
- The Command rules table covers every command, including those that emit nothing.
- A cross-module flow appears in the system overview, in the source module's diagram and in the target module's diagram.

Deciding what the model should be, rather than drawing it, belongs to `cratis-modeling-design-event-model`.

Read [provenance](references/provenance.md) when checking attribution.
