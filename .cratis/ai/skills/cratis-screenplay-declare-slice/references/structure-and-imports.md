<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/structure-and-imports.md -->
# Document structure, containers and imports

## Contents

- Application-root preambles
- Containers
- Imports and how a model is loaded
- Text on declarations
- Realization: `file` and inline blocks
- Names, escapes and optional values
- Structured values
- Seed data and named examples

Names in the examples are illustrative; the application's own domain language replaces them.

## Application-root preambles

For a new model, use `screenplay init <folder>` to write `application.play` with `reaction batches atomic` and `command reads protected`. Each preamble appears at most once across all composed documents, at the application root, before other declarations.

| Line | Effect | Use when |
| --- | --- | --- |
| `numbers exact` | Exact numeric literals in this file. Must be the first line of the file. Authoring-only: an exact-mode file is refused at executable binding (`PLAY0268`). | Decimal literals must not pass through floating point and no executable verdict is needed yet. |
| `domain <Qualified.Name>` | Names the application's domain. Put it before every other application declaration (`PLAY0004`). | Always, in the root document. |
| `reaction batches atomic` | Each trigger occurrence's direct productions commit together or not at all; a refusal branch's productions are a separate batch, and invoked commands decide separately. | Every new model. Add it to an existing model only as the owner's deliberate change, because it changes reaction semantics. |
| `command reads protected` | A command's `reads` state is protected against concurrent change; an omitted `by` uses the command identifier. | Any command decides from a `reads` view. |
| `time zone "<IANA id>"` | The application's business time zone. `time zone configurable default "<IANA id>"` lets the host override it. | Any rule uses `today`, `now` or a `calendar`. |

```play
domain Example.Desk
command reads protected
time zone "Europe/Oslo"
```

## Containers

| Declaration | Holds | Notes |
| --- | --- | --- |
| `module <Name>` | Features, free screens, templates, forms, examples | Sets the first address segment. Accepts `description`, `documentation`, `purpose`, `provide`, `available`, `authorize`, `depends on`. |
| `feature <Name>` | Slices, nested features, free screens, examples | Features nest to any depth; each level adds an address segment. Same members as a module. |
| `slice <Type> <Name>` | The declarations of one unit of behavior | `<Type>` is `StateChange`, `StateView`, `Automation` or `Translate`. |
| `depends on <Module[.Feature]>` | — | Authoring metadata, one target per line. Naming itself, an ancestor, a descendant or a target that does not resolve warns (`PLAY0554`); a target that matches more than one container warns `PLAY0198`. See Declared dependencies below. |
| `shows event <Path>` / `shows readmodel <Path>` | — | Slice member. Draws a linked copy of another slice's event or read model on this slice of the board. Declare the element once and show it elsewhere; never declare it a second time. The copy refers to the declaration, so renaming the declaration renames every placement. Presentation only: it adds nothing to the executable model. A malformed line is an error (`PLAY0953`); a name no event or read model has warns (`PLAY0954`); showing what the slice itself declares, or showing it twice, warns (`PLAY0955`). |

Write slices in story order, one whole slice after another, never grouped by kind: the slice that records a fact comes before the slices that project it, react to it or read a view built from it. The compiler reads the model as a timeline (modules in order, a feature's own slices before its sub-features) and reports a consumer placed before its producer as `PLAY0516` (information). Move the slice, or keep the order when the story really runs that way and say why. `PLAY0517` marks a group whose members depend on each other, which no reordering fixes; check whether the group is one slice split in two.

An address is `Module.Feature[.SubFeature].Slice.Declaration`. Addresses, not file paths, identify declarations, so moving a file never renames anything.

`concept`, `type`, `policy`, `audience`, `availability`, `purpose`, `persona`, `sink`, `eventsource`, `system`, `secret`, `trigger`, `statemachine`, `workflow`, `seed`, design and layout declarations belong to the application root, not to a slice. A `type` inside a slice is an unknown construct (`PLAY0029`).

### Declared dependencies

`depends on` is optional metadata that records intended coupling. It does not control execution or ordering, and it does not change the executable model, its revisions or its identities. It is still source text, so editing it changes the MCP source revision like any other edit.

- **Resolution.** A bare name searches the declaring container's siblings, then each ancestor's siblings, then root modules, and the nearest match wins: a nearer feature with the same name hides a module. A bare name never finds a feature inside another module. A dotted name matches any container whose address ends with it, so write enough segments to name one container: `<Module>.<Feature>`, and more nesting segments when that is still ambiguous (`PLAY0198`). A full address gets no priority over a longer address that ends with it: if `Billing.Invoices` is both a feature's full address and the end of `Sales.Billing.Invoices`, no dotted spelling names the shorter one alone; only a bare `Invoices` written in another feature of `Billing` reaches it. Otherwise rename a container.
- **Coverage.** The check runs only for a module or feature that declares at least one dependency. That container's own list must then cover every counted reference leaving it, including references from its descendant features:
  - event triggers;
  - read-model reads;
  - events used by projections, reducers, unique constraints and concurrency event lists;
  - commands invoked by reactions, screen actions and forms;
  - queries a screen shows or a form populates from, and screens it navigates to.

  Only references written inside slices are counted; forms declared directly on a module are not. References to events owned by an imported bounded context are never counted, whichever construct uses them.

  The `shows event` and `shows readmodel` slice placements are presentation and are not counted. Neither are specifications. References into the container itself or an ancestor's own slices are ignored. A module target covers all its features. Uncovered references whose producer is unambiguous are grouped by producer module, and each group gives one `PLAY0552` at the container header; a reference whose producer is ambiguous stays provisional and does not warn.
- **Lists are independent.** A parent's list never satisfies a child's list, and a child's never satisfies the parent's. Complete the child's list, or remove it to stop the child's own check. That stops only the child's check: the parent is checked only if it declares its own dependencies (its check already counts the child's references), and every other container with a list is still checked.
- Removing every `depends on` line from a container stops its check, and also drops the record of intended coupling. Prefer correcting the list.

## Imports and how a model is loaded

- **Folder input** compiles every `.play` file below the folder, including scratch files.
- **File input** compiles that file and whatever its quoted imports reach.

| Form | Meaning |
| --- | --- |
| `import "<pattern>"` | Imports `.play` files. The pattern is relative to the importing file: `*` within one folder, `**` any number of folders, `?` one character, `..` climbs. |
| The same line inside a `module` or `feature` | Places each imported file's top level in that container, so the file starts at slice (or feature) level without repeating the wrapper. Application-level declarations in the file still belong to the application. |
| `import Qualified.Name` | Names a contract from another application. It never loads a file. Add `from "<origin>"` to state the owning application. |

A file matched by several imports is imported once, at the deepest placement.

```play excerpt
domain Example.Parking

import "shared/*.play"

module Parking
  feature Permits
    import "permits/**/*.play"
```

A slice visible in a folder compile but missing from a root-file build is usually not reached by any import.

## Text on declarations

- `description "<one line>"` records meaning. For several lines, put a fenced `text` block under a bare `description` line.
- `documentation` with a fenced `markdown` block records the reasoning behind a tradeoff. It is accepted on modules, features, slices, commands, read models, graphs and events, not on queries or reaction triggers.

Neither text enforces anything.

## Realization: `file` and inline blocks

`file <repository-relative path>` names the source file that realizes a declaration so a reader can navigate to it. On a projection, an event, a read model or a concept it is additive: the declaration still states everything. The compiler never resolves the path.

A body that only code can state takes exactly one of:

- `file <path>`, or
- a fenced block with a language tag (for example a fence opened with three backticks and `csharp`).

The compiler recognizes the tags `csharp`, `java`, `typescript`, `react`, `html` and `sql`. It keeps the body text and never interprets it; a recognized tag does not make the body executable, because each execution target admits its own languages and roles. A tool that embeds the compiler can register more tags (see the language reference of `cratis-screenplay-onboard-workspace`).

Bodies are accepted on: a `policy`, a concept or command `validate`, a named `rule`, a command `handler`, a reducer `on` rule, a query `performer`, an operation phase, a system ability, a `constraint` (file only), a `generate rule`, an `identity` detail, a `provide` line, a screen, a behavior and a specification. Prefer the declarative form. Bodies are opaque to the standalone reference runner; use the execution target’s skill for body APIs and target checks.

`implementation` wraps optional ordered `hint "<text>"` lines and at most one `file` or fenced block. It is accepted on a command `handler`, an operation phase and a command property `rule`. Executable admission depends on the owner: a command with a valid output contract and a bodyless wrapper binds to a pending requirement, but cannot run its handler.

## Names, escapes and optional values

- `@name` escapes a property whose name is also a keyword: `@key String`, `@stream String`.
- A type is followed by `[]` for a collection and then `optional` for an absent value: `tags String[] optional`.
- Property modifiers follow the type in this order: `generated`, `identifier`, `subject`; or `key` alone on a read-model property.
- Strings use double quotes with backslash escapes.

## Structured values

Screenplay has no JSON; inline `{...}` or `[...]` is `PLAY0833`. An object or list is an indented block under the line that names it.

```play excerpt
shipTo
  street = "1 Harbor Road"
  city   = "Bergen"
lines
  item
    sku      = "A-1"
    quantity = 2
  item
    sku      = "B-7"
    quantity = 1
tags none
metadata empty
```

A block whose first line is `item` is a list; otherwise it is an object. `none` is an empty list and `empty` is an object without members.

A header without an inline value must open an indented block or end in `none` or `empty`. A bare header with nothing under it is an error, not an empty value: `PLAY0291` where a structured value is expected, such as a member inside a block, and the surrounding construct's own error elsewhere (`PLAY0044` for a bare line under `produces`).

An empty list, an object without members and `null` are three different values; write the one the target type accepts.

| Line | Value |
| --- | --- |
| `tags none` | An empty list. |
| `metadata empty` | An object without members. |
| `note = null` | Explicitly assigns `null`; does not omit the member. |

## Seed data and named examples

`seed` at the application root lists starting facts grouped by event source. It is operational metadata, not behavior in the executable model. Stage replay-checks each group before appending anything, warns and omits the entire group on refusal, and skips a source that already has events.

```play excerpt
seed "demo"
  for "11111111-1111-4111-8111-111111111111"
    DepotOpened
      name = "North depot"
```

`example <Name> : <Command or Event>` names a reusable filled-in value. Declare it in a slice, feature or module, and use it in a specification's `given` or `when` or as screen design data.

```play excerpt
example BookTomorrow : BookDesk
  deskId = "22222222-2222-4222-8222-222222222222"
  day    = "2030-01-02"
```
