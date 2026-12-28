---
name: cratis-screenplay-model-interaction
description: Use when modeling a Screenplay UI - screens over queries and commands, forms, toolbars, navigation, interactions, behaviors, templates, layouts, outlets, UI profiles, design systems, themes, sample data and strings. Not for command, event or query shape (cratis-screenplay-declare-slice), audience gates (cratis-screenplay-availability) or React implementation (cratis-arc-react-bind-slice).
license: LICENSE
compatibility: Requires the Screenplay CLI.
---
<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/SKILL.md -->

# Model screens, forms and interactions

Skills named below are in profile `cratis/screenplay` (`cratis-screenplay-*`), `cratis/stage` (`cratis-stage-*`) or `cratis/arc/react` (`cratis-arc-react-*`).

## What the UI layer is

A Screenplay model declares the UI next to the slices it uses. A `screen` reads a read model through a query and offers commands as actions. A `form` shapes a command's input. `on <trigger>` interactions and named `behavior`s wire gestures and events to actions. Layouts, templates and outlets give screens a shared shell. A `ui profile` selects a target's shell, theme and component packages.

The compiler checks references and shapes but never runs UI or evaluates a guard. A renderer (Stage, through Scene) realizes what it supports and reports the rest. Names are examples.

## When to use what

- **Screen placement.** Declare a screen inside the slice that owns its query (StateView) or its command (StateChange). Declare a *free* screen at document, module or feature level only when several slices reuse it; each slice then adopts it with `uses screen`.
- **Offering a command.** A plain `action <Command>` is the default. Use a guarded `action "<label>"` when the row's values decide which command runs or whether the action shows. Use a toolbar `item` or `button` when placement matters. Use `on click` with `execute` only for non-action gestures.
- **Forms.** Without a `form`, the renderer derives the input form from the command. Declare `form <Name> for <Command>` only to change labels, prefill, pickers, layout or post-submit behavior.
- **Behaviors.** Write `on <trigger>` inline for one-off wiring; declare a top-level `behavior` and attach it with `uses` when shared.
- **Shell.** Put shared chrome in a `layout` and `screen template`s; extend it with `outlet … extends` and `contribute to`, not per screen.
- **Code.** Use inline fenced code or `file <path>` only where declarative levels cannot.

## How it behaves

- **Action flow.** An action opens the command's input (its form) *before* running it. A `navigate to` under the action is where the user goes *after* success.
- **Subject.** `for item` binds the nearest data (with several collections, the one a table shows); `for screen` needs no selection. Omitted, it is `item` only with one collection, one required non-generated identifier and one matching key; otherwise `screen`.
- **Inputs.** A command input comes from, in order: a `with` or `parameter` binding, a toolbar `choose`, a same-named item field (case-sensitive), the item's one key of the same nominal concept, then the form or renderer ([command inputs](references/command-inputs.md)). Several matching keys warn (`PLAY0820`): write `with <input> from item.<key>`; nothing picks the first row or key. `for screen` never fills inputs from a row; guarded over collection data it warns (`PLAY0821`).
- **Guards.** The first true `when` wins and runs once. A missing field compares false. A null matches only `== null`. With no item or selected row nothing runs, not even `otherwise`. A failed command never falls through. A guard decides what is offered, not what the command accepts.
- **Interactions accumulate** outermost first: layout, module, feature, screen template, dialog template, form, screen, section, slot, table. A behavior's `order` changes this.
- **Continuations.** `on success` and `on failure` follow `execute`, `refresh`, `confirm`, `open dialog <Template>` and `raise`. `on result` follows only `open dialog <Template>`; `open dialog screen <Screen>` (ESM v84) takes none and `on result` is `PLAY1246` ([screen dialogs](references/shell-and-data.md#screen-dialogs-esm-v84)). Nesting caps at 16.
- **Returned values.** In `on submit` and in an `execute … on success`, a bare name resolves to the nearest successful command response (`returns`). A same-named form field or behavior parameter wins. `on failure` cannot read a response.
- **Diagnostics.** Unresolved screen, query, behavior and dialog references and missing or ambiguous action subjects warn. Malformed syntax (including invalid `for` values) and wrong `uses` arguments are errors.
- **Exports.** The source UI contract (`screenplay-ui/1`) carries data, actions, navigation, layout, optional Scene and extensions. UI JSON omits availability and full behavior wiring. Admission carries data and plain-action gates into ESM and can refuse unsupported constructs. Resolve blueprint references in the host catalogue.
- **Stage realization.** An item action needs exactly one row from this screen’s tables or boards, or its row menu’s row. See [Stage behavior](references/shell-and-data.md) before calling a screen runnable.

## Default path

Plan with [Screen design](references/screen-design.md). For tables and actions, run `cratis screenplay guide` or use the example.

1. Put the list in the StateView slice: `title`, `data <ReadModel>[] via query <Query>`, `table` columns and `on row-click navigate to <Detail> by <detail's key>`, not the row's field.
2. For commands needing no selection, add `action <Command> for screen` with a `label`.
3. Use `presentation placement "row-menu"` for item actions so the table supplies the row without navigating. Use a keyed query and read-only `summary` for details.
4. Add a `form` only to change defaults, such as labels or opening the item after submit.
5. Compile, inspect the UI contract, check ESM admission and try each action in the intended renderer.

```play excerpt
module Facilities
  form ReportFaultForm for ReportFault
    field location label "Location"
    on submit
      navigate to WorkOrderDetails
        with id from id

  feature WorkOrders
    slice StateView OpenWorkOrders
      screen WorkOrders
        title "Open work orders"
        data WorkOrder[] via query OpenWorkOrders
        action ReportFault for screen
          label "Report a fault"
        action CloseWorkOrder for item
          label "Close"
          with id from item.id
          presentation placement "row-menu"
        table WorkOrder
          column location label "Location"
          on row-click navigate to WorkOrderDetails by id

      screen WorkOrderDetails
        title "Work order"
        data WorkOrder via query WorkOrderById by id
        summary WorkOrder
          field location label "Location"
```

`ReportFault` returns `id`; `with id from id` in `on submit` reads it.

## Capability catalog

### Screens and data

- `screen <Name>` — owned by a slice, or free at document, module or feature level.
- `title "…"|$strings.<key>`; `description "…"` (one per screen).
- `title "<fallback>"|$strings.<key> from data <ReadModel>.<property>` — the heading shows [the item's property](references/data-bound-title.md).
- `data <ReadModel>` | `data <ReadModel>[]`, then `via query <Query> [by <param>]` — what the screen shows; `by` takes a scalar argument only (a composite key is refused, `PLAY0661`).
- Groups, identity details and caller-keyed queries are never screen-side: [caller and groups](references/shell-and-data.md#caller-groups-and-identity).
- `filter <argument> = <literal>` under `data … via query` — [a fixed value](references/fixed-filters.md) for one caller-supplied filter.
- `available for|when|with …` on `data` or `action` — narrow who sees the element; never widens the command or query (`PLAY1172`).
- `data <Shape>[] [as <alias>]` (no `via`) — a free screen's *need*; `shape <Name>` (top level) declares typed fields for it.
- `uses screen <Screen>` in a slice, then `data <need|alias> via query <Query> [by <param>]` and `<field> from <path>` where the names differ — adopt a free screen. Unadopted: design-only (`PLAY1164`, information). Unprovided need: warning (`PLAY1155`). Misfit provision: error ([adoption checks](references/shell-and-data.md)).
- Names resolve inside-out; qualify (`Queue.All`) when ambiguous.
- `sketch|mockup|image <path>` — visuals only; never executed.
- `file <path>` — an external file realizes the screen; a fenced `react|typescript|html|csharp` block in a section or slot realizes that part inline.

### Actions and subjects

- `action <Command> [for item|screen]` — offer a command; children: `label "…"`, `with <input> from <binding>`, `navigate to <Screen>`.
- `presentation <key> "…"` — renderer hints for a plain `action <Command> for item`. With `placement "row-menu"`, Stage uses each row’s menu only if the composed screen has exactly one table; otherwise it is inline and needs a selected row.
- `action "<label>" [for item|screen]` + `when <cond> execute <Command>` (with nested `with`) … + `otherwise hidden` | `otherwise execute <Command>` — a guarded action; at most one `navigate to`. It opens no form; `with` must supply [every required input](references/command-inputs.md#guarded-actions).
- Conditions: `item.<path>` `== != > >= < <= contains` or `starts with` a literal, combined with `and`, `or` and parentheses.

### Widgets

- `section <name>` — a titled group of directives; takes interactions like a screen.
- `table <name>` + `column <field> [label "…"]` + `on row-click navigate to <Screen> [by <param>]`.
- `search sets <Query>.<filter> [label "…"]` in a `table` — wires its search box (at most one): [table search](references/table-search.md).
- `summary <ReadModel>` + `field <field> label "…"` — read-only facts.
- `toolbar [<name>]` with `item <id> action <Command> [for item|screen]` (children `label`, `icon`, `confirm "…"`, `enabled when <cond>`, `parameter <p> from <binding>`, `choose`), `item <id> dialog <DialogTemplate>`, `item <id> dialog screen <Screen>` (with `parameter`) and `item <id> navigate to <Screen>`.
- `button <id> title "…" [slice <Slice>] [emphasis primary|secondary|quiet] [icon <i>] [for item|screen] [opens dialog|drawer|in slot <n>]` — invoke a StateChange slice. Children: `runs` (issue directly, no form; cannot be combined with `opens`), `runs close|submit|refresh`, `enabled when`, `confirm`, `authorize`, `before|after <id>`, `choose <input> from query <Query> show <field>` ([command inputs](references/command-inputs.md)).
- `fits <dialog|drawer|pane|panel|page>[, …]` — preferred surfaces for a slice screen, in order.
- `component <Package.Component> <name>` — a package component. Children: [directives, boards](references/components.md). Bindings and extension components: [bindings](references/bindings.md).
- Row status: a `tone <name>` block on the query, shown with a words column, never `row tone`: [row status](references/row-status.md).
- `show <Screen> by <param> from <element>.selection` — in a template slot, show a detail screen for a table or component selection.

### Navigation

- `navigate to <Screen> [by <param>]` as a screen directive, an action child or a toolbar item — takes `route "<path>"`, `slot <name>` and `parameter <p> from data|query|component|literal <binding>`.
- In an interaction, `navigate to <Screen>` takes only `with <name> from <binding>`; `on success` or `on failure` under it is an error.
- `navigate back` (interaction) — return to the previous screen.
- `--check navigation` (`PLAY0537`): [unreachable screens](references/navigation-reachability.md).
- `outlet <name> of navigation [in <slot>]` on a layout, with `logo` and `default <id> …`: [outlet details](references/shell-and-data.md).

### Forms

[Decision inputs](references/decision-inputs.md) separates user input from server-owned values.

- `form <Name> for <Command>` (module level) — found through the action that runs the command.
- `description "…"`; `generation auto` (fields generated from command metadata) | `generation manual` (the authored fields are the contract).
- `populate via query <Query> [by <param>]` | `populate from item` — prefill.
- `field <input> [from <source>] [label "…"]` or `field <input> compose using <Composer>` — field rules; child `choose from query <Query> show <field>` makes it a picker, sometimes inferred ([command inputs](references/command-inputs.md)).
- `columns auto` | `columns manual` with `column <field> [label "…"]` — which command properties the form shows, in order, with labels; `auto` infers them, `manual` fixes the order. Independent of `layout`.
- `layout` with `column <n> [width <w>] [min <w>] [max <w>]`, `columnGap <w>`, `rowGap <w>`, and `place <field> row <r> column <c> [rowSpan <n>] [columnSpan <n>] [width <w>]`. Widths are `auto`, `<n>fr`, `<n>px` or `<n>%`.
- `on submit navigate to <Screen> [by <param>]` (one line) or an `on submit` block with actions. Other `on <trigger>` lines and `uses` attach behaviors.

### Interactions and behaviors

- `on <trigger>` — anonymous wiring. Triggers: `click`, `double click`, `select`, `submit`, `change`, `load`, `unload`, `enter`, `leave`, `event <Event>`, `interval <n> second(s)|minute(s)|hour(s)|day(s)`, a declared application trigger (uppercase name), an extension component's signal, or `<System>.<Trigger>`.
- Body: actions in order, or `when <cond>` alternatives with an optional `otherwise`. Alternatives are allowed only on `click`, `double click`, `select` and `change`. `where <cond>` filters a `change`; on other gestures write `when` alternatives (`where` warns there, `PLAY0564`).
- `on change` binds `item` (the row with the new value), `value` and `previous`.
- `execute <Command>` — run a command; `with <input> from <binding>`.
- `open dialog <DialogTemplate>` | `open dialog screen <Screen>` (`with <key> from <binding>` for every target key) | `close dialog`.
- `refresh <Query>` — re-read a query.
- `set <target> to <value>` — set screen state.
- `notify info|warning|error "<msg>"|$strings.<key>|<path>` — show a notification.
- `confirm "<msg>"` — ask first; continue in `on success` or `on failure`.
- `raise <ApplicationTrigger>` — fire a declared application trigger (`trigger <Name>` with fields, top level); pass fields with `with`.
- `behavior <Name>` (top level only, not in a module) with `description`, `parameter <name> [<Type>]`, `order <n>` and `on …` blocks — reusable wiring.
- `uses <Behavior>` with `<param> <argument>` lines — attach a behavior at any level that takes interactions.

### Shell: layouts, templates, outlets and contributions

See [Shell and design](references/shell-and-data.md) for the shell skeleton, `arrangement freeform`, `exposure for <Owner>` (what users of a template may change), root template options and target checks.

- `layout <Name>` (top level) — slots `<name> [page|pane|panel] [routed [by <p>]] [primary] [optional]`, `slot <name>` (a fill point for components), plus `category <name>`, `type <name>`, `exposes <name> [<Type>]`, outlets, `arrangement`, `scopes` and interactions. A layout a profile uses as root template needs a `content` slot.
- `screen template <Name>` (in a module) — `fits slot <s>`, slots, outlets, `display "…"`, `description "…"`, `scopes <scope>, …` (`application`, `module`, `feature`, `subfeature`, `slice [statechange|stateview]`) or `scopes none`, and `content <slot>` holding screen directives the template itself renders in one of its slots.
- `dialog template <Name>` — like a screen template without `fits slot`; its `outlet … of actions` holds the footer buttons (`runs close|submit`).
- `template <Name>` in a screen, plus filled slots holding screen directives, applies a template. A bare `template <Name>` at application, module, feature or slice scope sets the default; the nearest wins. `template blueprint <Blueprint> <Name> [version "<range>"]` uses a package template.
- `outlet <name> of actions|filters|tabs|stats|navigation [for item|screen] [in <slot>]` — an extension point, allowed only on layouts and templates. Its items are `default <id> title "…" …` lines (the item form without its keyword), for example `default refresh title "Refresh" runs refresh`.
- `outlet <name> inherits|extends|overrides` in a module, feature or slice screen — `inherits` keeps the inherited items (lists nothing), `extends` adds after them, `overrides` replaces them. Refine with `hide <id>`, `before|after <id>` and item lines: `button …`, `group <id> title "…" [icon <i>]` (nested buttons), `filter <id> title "…" [sets <Query>.<param>]`, `tab <id> title "…" [shows <Screen>]`, `stat <id> title "…" [value from <SingleQuery>.<field>]`, navigation `item`.
- `contribute to <Outlet>` (module or feature) — `navigate to <Screen> [by <p>]`, `label`, `order <n>`, `id`, `icon`, `presentation`, `group`, `destination slot <n> | dialog <DialogTemplate> | external "<route>"`, or item lines of the outlet's kind. Inside a screen, `contribute to <Outlet> [order <n>]` contributes screen directives.
- `arrangement flow` — reflow a `row|column|grid [gap <n>]` tree; leaves set `width|height <n>`, `grow`, `span <n>`. Replace the tree for `when width <class>[, height <class>]` or `when height <class>` (`compact` or `regular`). Do not mix flow and freeform.

### Profiles, design, sample data and strings

Rules: [Localized strings](references/localized-strings.md).

- `ui profile <Name>` (top level; several allowed) — `target platform`, `target size compact|regular|expanded`, `theme`, `root template [blueprint <Bp>] <Name> [version "<range>"]` with `option <n> <v>`, `identity` (`name`, `logo initials|icon|image`, `show name`), `appearance` → `color scheme light|dark|system`, `new screens use template …`, `packages` (in priority order, `core` as fallback), `icons` and `sample data` (`active <Pack>`, `shape <S> maps to <ReadModel>`, `bind <ReadModel> to <Pack>`). A screen never names one.
- `design system <Name>` (top level, once) — `modes`, `default theme` (required), `tokens` by category (color, space, size, radius, border, shadow, font, type, motion, opacity, z), `components` with `parts`, `variant` and `state`, `words` and `rules contrast <part> on <part> at least <ratio>`.
- `theme <Name>` (top level) — `implements <DesignSystem>`, `compatible with <Package>`, `palette`, `values`, and per-mode blocks. Every color token needs a value in every mode. A profile's theme must implement the design system.
- `sample data <Name>` (top level) — `title`, `locale`, and `shape <ReadModel>` with `row` and `<field> = <literal>` (nested rows for collections). Activate it from a profile.
- `<base>.<locale>.strings` companion files with `key = "value"` — use `$strings.<key>` for titles, labels, toolbar button titles, notify, confirm and validation messages.
  - Values use ICU 1 apostrophe quoting (`''`, `'{'`); placeholders can be simple, `plural`, `selectordinal` or `select` (each choice needs an `other` branch).

### Tools and SDK surfaces

- `screenplay <root>` — compile; `screenplay export <root> --format ui [--scope <scope>] --output screens.json` — export the source UI contract.
- `screenplay export <root> --screens [--scope <scope>] --output model.esm.json` — admit screens into ESM (the default export format); `--screens` is ESM-only. Both take module, nested feature or slice scopes.
- MCP `read-workspace`: `view: "ui-contract"` reads the source contract; `view: "executable-model"` needs `screens: true` to admit screens. `ui-profiles` reads shell, design system and themes; optionally select `name`.
- In-process UI-contract and admission APIs and Stage query performer bodies are C#-only.
- Studio Design: read the active catalogue and template set, then use checked edits or offer choices without applying them. Operation catalog and refusal workflow: [Design in Studio](references/shell-and-data.md).

## References and hand-offs

- Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.
- Command, query, read-model, policy and role shape: `cratis-screenplay-declare-slice`. Audience gates (a module gate covers its forms, screens, commands and queries): `cratis-screenplay-availability`. Stage: `cratis-stage-render-slice`. React: `cratis-arc-react-bind-slice`.
- Read [provenance](references/provenance.md) when checking attribution.
