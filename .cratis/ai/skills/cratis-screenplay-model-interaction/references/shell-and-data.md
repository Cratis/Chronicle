<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/shell-and-data.md -->
# Shell, profile and design

## Contents

- Shell skeleton
- Freeform arrangement and exposure
- Root template, shell options and appearance
- Design system and themes
- Page canvas
- Check a screen in its real shell
- Free screen adoption checks
- Stage behavior
- Design in Studio
- Design operations
- Caller, groups and identity
- Screen dialogs (ESM v84)
- Navigation outlet details

Read this when you declare or debug the shared shell: layouts, templates, outlets, contributions, UI profiles, design systems, themes or sample data. Names are illustrative. This skeleton compiles as written; names are illustrative.

## Shell skeleton

```play
layout Workbench
  category "Shells"
  header
  nav pane
  main page routed primary
  content
  outlet sidebar of navigation in nav
    logo image "https://example.com/logo.svg" title "Facilities"
    default home title "Home" target Facilities
  outlet topActions of actions in header
    default help title "Help" runs refresh
  arrangement flow
    column
      header
      row gap 16
        nav width 240
        main grow

ui profile Desk
  target platform web
  target size regular
  root template Workbench
  identity
    name "Facilities"
    logo initials "FA"
  appearance
    color scheme system
  packages
    core
  sample data
    active Demo

sample data Demo
  shape WorkOrder
    row
      location = "Lobby"

concept WorkOrderId : Uuid

module Facilities
  dialog template ConfirmClose
    category "Dialogs"
    content
    outlet footer of actions
      default cancel title "Cancel" runs close
      default ok title "Close it" runs submit

  screen template Board
    category "Pages"
    fits slot main
    content

  outlet topActions extends
    hide help
    group more title "More" icon dots
      button report title "Report" slice ReportFault

  contribute to sidebar
    navigate to WorkOrders
    label "Work orders"
    order 10

  feature WorkOrders
    slice StateChange ReportFault
      command ReportFault
        id       WorkOrderId generated identifier
        location String
        produces FaultReported
          for id
          location = location

      event FaultReported
        location String

      screen ReportFaultPage
        action ReportFault for screen

    slice StateView OpenWorkOrders
      readmodel WorkOrder
        id       WorkOrderId key
        location String

      projection WorkOrderProjection => WorkOrder
        from FaultReported
          id       = $eventSourceId
          location = location

      query OpenWorkOrders => observable WorkOrder[]

      screen WorkOrders
        title "Work orders"
        data WorkOrder[] via query OpenWorkOrders
        table WorkOrder
          column location label "Location"
```

To ship the logo with the model, use `/assets/logo.svg` and put `logo.svg` in `<model root>/assets/` or the host warns `PLAY1231`; Studio previews show only `data:` logos.

- A layout or template lists outlet items as `default <id> …`. A refinement (`outlet <name> extends`) or a `contribute to` uses the item keyword (`button`, `group`, `filter`, `tab`, `stat`, `item`).
- Give every template a `category` (`PLAY0720`). A root template needs a `content` slot. A stat reads a single-result query. A button's slice needs a screen when its command takes input.

## Freeform arrangement and exposure

- `arrangement freeform` — set a canvas `variant width <class>, height <class>` with `place <slot> at <x>,<y> size <w>|fill,<h>|fill` or `place <slot> hidden`. Do not mix flow and freeform.
- `exposure for <Owner>` with `property <component>.<path> [label "…"] [operations add,remove,reorder,edit-fields|none] [fields …|none] [reexposes <Owner>]` — what users of a template may change. `instance <Screen|Template>` with `set <component>.<path> = <value>` and `items <component>.<path>` — the values used.

## Root template, shell options and appearance

A `ui profile` selects and configures the shell around every screen:

```play excerpt
ui profile Web
  packages
    core
    Cratis.Blueprint.Default
  root template blueprint Cratis.Blueprint.Default AppShell
    option navigationMode slim
    option showFooter false
  appearance
    color scheme dark
  new screens use template Board
```

- A blueprint that supplies the root must be listed under the profile's `packages`; without that line the root is refused (`PLAY0792`), even when the blueprint is installed.
- `Board` is the `screen template` the skeleton above declares in its module. A name without `blueprint` must be a template declared in the document (`PLAY0790`); write `new screens use template blueprint <Blueprint> <Name>` to start from a blueprint's template.

- `root template <Name>` names a layout or an application-scope screen template in the document; `root template blueprint <Blueprint> <Name>` takes it from a blueprint listed under the profile's `packages`. `version "<range>"` is an optional pin for blueprint templates only; leave it out unless the team has decided on a range. One root template per profile.
- `option <name> <value>` under the root sets something the shell exposes. A value is a bare word, quoted text, a number, `true` or `false`; set each name once. Your own shell exposes the properties of its `exposure for <Shell>`; a shell with no exposure has no options.
- Options of the default blueprint's application shell, as Stage applies them: `navigationMode` (`static`, `overlay`, `slim`, `slim-plus`, `compact`, `horizontal`, `reveal`, `drawer`), `menuTheme`, `showFooter` and `showThemeSwitcher` (both flags, default `true`). The footer's default text is the application's name. The theme switcher is also left out when `color scheme` is `light` or `dark` (the scheme is pinned) or the blueprint offers one theme. Stage reports an option or value the shell does not understand; it never drops one silently.
- `appearance` holds `color scheme light|dark|system`; `system` follows the operating system. Put accent, corner radius and font in the theme's tokens: `accent`, `corners` and `font` under `appearance` are retired forms that still read and warn (`PLAY0929`).
- `new screens use template <Name>` sets the starting template for new screens in a designer. It changes no existing screen.
- The older `layout <Name>` line in a profile still selects the shell and warns (`PLAY0791`); `root template` wins when both are present.
- Stage never falls back to another shell. A root template the application cannot start with is a finding when planning a render, and an explicit start-up message in a running sandbox.

| Code | Meaning | Do |
| --- | --- | --- |
| `PLAY0788` | `version` on an own template, or a second `new screens use template` | Remove it |
| `PLAY0789` | Duplicate `identity` or `appearance` block or setting | Keep one |
| `PLAY0790` | The template is not declared, or its blueprint does not ship it | Fix the name |
| `PLAY0792` | The blueprint is not in the profile's `packages`, or is not installed | List or install it |
| `PLAY0793` (warning) | The installed blueprint does not satisfy the `version` pin | Change the pin or the installed blueprint |
| `PLAY0794` | The template cannot be a shell: a dialog template, a screen template that fits a slot or lacks `scopes application`, a layout whose `scopes` leave out `application`, or a layout of a content `type` | Choose a layout or an application-scope template |
| `PLAY0795` | The shell has no `content` slot | Add the slot |
| `PLAY0796` (warning) | The shell does not expose the option | Declare it in the shell's exposure or remove the line |
| `PLAY0797` | A color scheme or `identity` value is not allowed (blank name, logo initials longer than two characters, unknown icon, unsupported image) | Correct the value |
| `PLAY0798` | More than one `root template` | Keep one |
| `PLAY0799` | The new-screen default is a layout, an application-scope root, or a template whose `scopes` leave out `feature` | Choose a feature-scope template |

Checks that depend on what a blueprint ships (`PLAY0790`, `PLAY0792`, `PLAY0793` and blueprint options) need the installed blueprint catalog, so they appear in a host that has it, such as Stage.

## Design system and themes

A design system declares tokens once, and each `theme` implements it with a value for every color token in every mode:

```play
design system FacilitiesDesign
  modes light, dark
  default theme Plain
  tokens
    color
      surface "page background"

theme Plain
  implements FacilitiesDesign
  compatible with core
  palette
    white = "#FFFFFF"
    ink   = "#111827"
  light
    color.surface = palette.white
  dark
    color.surface = palette.ink
```

## Page canvas

The page around and below any root template (an own `layout`, an own application-scope `screen template` or a blueprint template) takes its background, text colour and font from the design system's `Shell` component: its `default` variant, parts `background`, `text` and `font`, resolved in the profile's `color scheme`. An own root template does not paint the page and must not hand-paint it with its own background, colour or font; give the design system a `Shell` instead. A design system without `Shell` leaves the canvas to the theme package's ground for the scheme, with no diagnostic, so a missing `Shell` is silent. This model validates as written:

```play
design system FacilitiesDesign
  modes light, dark
  default theme Plain
  tokens
    color
      surface "page background"
      text "body text"
    font
      sans "interface font"
  components
    Shell
      parts background, text, font
      variant default
        background = color.surface
        text       = color.text
        font       = font.sans

theme Plain
  implements FacilitiesDesign
  palette
    white = "#FFFFFF"
    ink   = "#111827"
  values
    font.sans = "inter"
  light
    color.surface = palette.white
    color.text    = palette.ink
  dark
    color.surface = palette.ink
    color.text    = palette.white

layout Workbench
  category "Shells"
  content

ui profile Desk
  target platform web
  target size regular
  root template Workbench
  appearance
    color scheme dark
```

The renderer applies the canvas (Cratis/Scene); the compiler only checks the declarations, so a `Shell` that is wrong for the page shows no diagnostic either.

## Check a screen in its real shell

1. Find the active UI profile and its root template. The layout owns the shell outlets; modules extend and contribute to them. A toolbar button that opens a StateChange slice doesn't declare a second command or change the routed screen.
2. Resolve a component through the profile's packages: later packages shadow earlier ones, `core` is the fallback, and `Package.Component` pins one. If the look differs, check the profile's theme before changing a design-system token.
3. For a free screen, check that every adopting slice provides each need with the right cardinality, fields and arguments. An unadopted screen is design-only and proves no route or query.
4. Follow a real submission: the form sends the command once with the intended inputs, not the table's selected key. A UI export or an admitted screen does not prove that every gesture works on the target.

A collection filter narrows rows; it is not tenant isolation. Check cross-tenant denial on the backend, not through a hidden filter or a disabled control.

## Free screen adoption checks

A free screen is declared outside any slice and states its needs (`data <Shape>[] [as <alias>]`, no `via query`). A slice adopts it with `uses screen <Screen>` and provides each need from one of its own queries. The compiler treats the three situations differently; report each at its real severity.

| Situation | Code | Severity and consequence |
| --- | --- | --- |
| No slice adopts the free screen | `PLAY1164` | Information. The screen is design-only: it never blocks the rest of the model, never enters the executable model and is not in the UI contract. |
| A screen a slice adopts or declares has a need no provision supplies | `PLAY1155` | Warning while the model is being built. It fails wherever warnings are errors (`--warnaserror`, a gate file's `warningsAsErrors`), and executable screen admission refuses the model, naming the screen and the shape. |
| The providing query returns a list where the need is single, or a single value where it is a list | `PLAY1159` | Error. |
| A field the screen reads, or its `shape` declares, is not a property of the query's read model, by name or through `<field> from <path>` | `PLAY1160` | Error. |
| The providing property has another type than the `shape` declares (a concept stands for its underlying primitive) | `PLAY1161` | Error. |
| `by` names a parameter the providing query does not declare | `PLAY1162` | Error. |
| A `<field> from <path>` mapping names a field the screen does not read and its `shape` does not declare | `PLAY1163` | Error. |
| A provision names a need the screen does not have, one the screen already sources with its own `data <ReadModel> via query`, or the same need twice | `PLAY1156`, `PLAY1157`, `PLAY1158` | Error. |
| A slice adopts the same screen twice; a screen needs the same shape twice without distinct `as <alias>` names | `PLAY1154`, `PLAY1153` | Error. |

- Leave a design-only screen unadopted until a slice really supplies its data. Do not add an empty `uses screen` to silence `PLAY1164`: that trades information for the `PLAY1155` warning.
- Provide every need before the release gate. A model that compiles with `PLAY1155` is not releasable under warnings-as-errors and its screens are not admitted.
- A need counts as data for an action or guarded interaction subject, but fills inputs only from a top-level `shape`. A need beside a query in the same container is ambiguous (`PLAY0346`): move the query and its table into a section of their own.
- Fix a provision error at the provision: return the right cardinality, map the differing field with `<field> from <path>`, or correct the query. Never loosen the `shape` to make a wrong query fit.

## Stage behavior

- A plain `for item` action is disabled without one selected row from the current screen's tables or boards. A row menu supplies its own row. Keep a summary-only detail screen read-only unless its action can run without row selection.
- Guarded actions and guarded `click`, `double click`, `select` and `change` interactions use `item.<field>` comparisons with literals. An unevaluable condition refuses the selection; unsupported actions or interactions are refused (`STAGE-SCENE-ACTION-001`, `STAGE-SCENE-INTERACTION-001`), never run unguarded.
- A double click does not first run the single-click handler. After an item `on change` on a component that presents items (such as a board), Stage re-reads the queries.
- In the semantic sandbox and rendered apps, `choose from query <Query> show <member>` renders a picker that submits the row's key; a query that cannot supply it leaves a plain input (`STAGE-SCENE-REFERENCE-002`), as does the legacy `eventmodel` sandbox (`STAGE-SCENE-FORM-004`). In the default Scene composition, toolbar item parameters and non-emphasis presentation are omitted (`STAGE-SCENE-TOOLBAR-001`, `STAGE-SCENE-TOOLBAR-002`). Check the actual target rather than treating compilation as a rendering test.
- These compile, and most pass target admission, but do not work in Stage as written:

| Written | What Stage does | Write instead |
| --- | --- | --- |
| A `screen template` that fits, or a screen that fills, a slot the `arrangement` of its layout or template never places | The content is not shown; in the shell the screen is blank. The compiler warns with `PLAY1274`; an older compiler gives no warning | Fit a slot the arrangement places, usually `main` |
| `title`, `description` or `outlet … extends` beside `template` in a screen | The Cratis target refuses to plan (`CLI-RENDER-027`) | Drop the title; put the outlet refinement on the feature |
| An outlet `filter` that sets an enumeration parameter | A free-text box, not a choice. Partly typed values are refused | Tell the user the values, or offer one screen per value with a fixed filter |
| A `summary` field that names a child collection | Raw JSON | A read model with one row per entry, in a `table` over a list query. The query declares no order |
| A guarded action on a table whose `on row-click` navigates | It needs a selected row, and the click leaves the screen | A plain action with `presentation placement "row-menu"`; the command refuses what the guard would hide |

## Design in Studio

Studio's Design canvas edits screen presentation, not slice behavior. Designed screens are stored as Screenplay; a slice must adopt a free screen before it appears in the application UI contract.

1. Read the current screen and its revision, then query the active catalogue for templates, outlets, components, property kinds and choices, variants, tokens and profile values. Use the component and template list/describe tools, the design-system and model query tools, and read comments tied to the selection. Bind only the model's available shapes, queries and commands. Use the selected screen or stable element ID as the target. If the session restricts the template set, choose only from that set; catalogue membership alone does not override it. Respect outlet acceptance and capacity and use variants exposed by both the package and the design system.
2. Prefer checked operations for existing screens. Start a screen on an approved template with `addScreen`; use the whole-screen write when the new screen needs authored Screenplay content. That write takes exactly one free screen and any shape declarations it needs. Read the host's tool schemas rather than assuming how tool names are exposed.
3. Submit related edits together. `ApplyOperations` checks them in order against a working design and commits the batch only if the edits and the resulting Screenplay pass. If the batch fails, none of its edits persist, even when an individual outcome says it passed. Check the top-level `applied`, diagnostics and `changed` screens; verify each recorded revision (or the screen set for removal or reorder) after the turn before reporting a change.
4. On refusal, read the code, reason and any alternatives. Retry an allowed alternative only if it satisfies the intent. Do not add HTML, CSS, or per-element colors, shadows, or pixel spacing. Offer a supported variant, compatible profile setting, or a design-system proposal instead. If the design system lacks a token, variant, word, template or component, propose it to the draft for separate review and activation; the proposal changes no screen.
5. Offer variations or tweaks when the person should choose. Variations can rearrange a screen on other allowed templates or use whole Screenplay candidates via the variation tool. Tweaks address values the design already exposes: a profile choice or accent hue, a component choice property, or a token. Offering either changes nothing; only a later choice applies an edit, and a token tweak proposes a draft change instead. Finish the turn with the actual result or refusal, not a promise that a proposal has been applied.

## Design operations

Send an array of objects with a case-sensitive `op`. For element operations, name exactly one target (`screen` or, when editing a template, `template`). An `element` identifies an existing element by ID.

- `addScreen` — `name`, `template`: add a screen on an approved template and append it to the screen set.
- `removeScreen` — `name`: remove a screen from the design; check for links left dangling.
- `moveScreen` — `name`, `index`: reorder an existing screen in the screen set.
- `addTemplate` — `name`, `slots`, optional `displayName`, `description`, `fitsSlot`, `type`, `arrangement`, `outlets`: declare a new template in template mode. A slot has `name` and can set `description`, `optional`, `primary` and `accepts`.
- `addSlot` — `template`, `slot`, optional `index`: add a slot to an editable template.
- `removeSlot` — `template`, `slot` name: remove a slot that the arrangement does not reference.
- `arrange` — `template`, `arrangement`: replace the arrangement with one using the template's declared slots.
- `insert` — `outlet`, `component`, optional `index`, `id`, `props`: place a catalogue component; omit `id` to generate one.
- `set` — `element`, `prop`, `value`: set a declared property to an allowed value.
- `remove` — `element`: delete an element from its outlet.
- `move` — `element`, `outlet`, optional `index`: move an element to an outlet that accepts it, or change its position.
- `link` — `element`, `to`, optional `prop`: point a navigable element at an existing screen.
- `profile` — `key`, `value`: change the active profile's `theme`, `colorScheme`, `accent`, `corners`, `font`, `rootTemplate` or `newScreenTemplate`.
- `variations` — `screen`, optional `templates`: offer up to three layouts; do not select one on the person's behalf.
- `tweaks` — `controls`: offer up to five choices or hue controls with `label`, `kind`, `address`, and optional `options`; do not change the values on offer.
- `refuse` — `code`, `reason`, optional `alternatives`: record an unavailable request, not a design edit. In a mixed batch it records the refusal only if the real edits succeed; it is not an instruction to abort those edits.

Each refusal alternative has a `label` and can carry `operations` or a design-system `proposal`. Alternatives are not applied by recording the refusal.
A tweak `address` names a `kind` and its target: `profile` with `key`, `property` with `screen` (or `template`), `element` and `prop`, or `token` with its `token` address. Use `kind: "hue"` on the control for the accent or a color token; use `kind: "choice"` for predefined values, optionally narrowing the offered `options` to allowed choices.

## Caller, groups and identity

- A screen never names a group or an identity detail. Membership reaches a screen only through the `authorize` policy of its command or query (`require group "<Name>"`, ESM v80; see `cratis-screenplay-declare-slice`).
- A policy, fixed row filter or availability gate that reads a declared `identity` detail is `PLAY1237` (ESM v81). Details are authoring shape and event-mapping input only.
- A query key declared `by <part> <Type> from $identity.id|userName` (ESM v83) is filled from the signed-in caller. The screen's `data … via query … by <param>` supplies request arguments only, so the screen does not pass that part. `filter … from` and `scoped to identity` are refused (`PLAY0268`).

## Screen dialogs (ESM v84)

`open dialog screen <Screen>` opens an existing screen over the current one, which stays active; the screen is the dialog content, so no dialog template is needed. Bind every key of the target with `with <key> from <binding>`. Stage refuses every screen-dialog opener in the rendered scope (`STAGE-ESM-094`), so a Stage-delivered screen needs page navigation or a dialog template instead:

```play excerpt
table InvoiceListReadModel
  on double click
    open dialog screen InvoiceDetails
      with invoiceId from item.invoiceId
```

A toolbar says the same with `item <name> dialog screen <Screen>` and `parameter <key> from <binding>`:

```play excerpt
toolbar invoiceActions
  item details dialog screen InvoiceDetails
    label "Invoice details"
    icon details
    parameter invoiceId from component invoiceGrid.selected.invoiceId
```

- The target resolves in the normal screen scope. An unknown or ambiguous name warns (`PLAY1242`); qualify it. A `fits` list on the target must include `dialog` (`PLAY1243`); no list is allowed.
- Every key is bound once and only target keys are named (`PLAY1244`; also when two target queries use one key name for different arguments). A missing key is `PLAY1245`, reported for each omission. A composite query key the target adopts by provision is `PLAY0661` at the opener.
- No `on success` or `on failure` (the action has no outcome), and no `on result`: a screen dialog returns nothing, and a payload needs its own future contract.

```play excerpt
on double click
  open dialog screen InvoiceDetails
    with invoiceId from item.invoiceId
    on result
      refresh ListInvoices
```

The last example is refused with `PLAY1246`. `close dialog` dismisses only the innermost dialog and returns nothing. `open dialog <DialogTemplate>` and `item <name> dialog <DialogTemplate>` keep their meaning, also for a template named `screen`.

The ESM records the navigation as `opens: "screen-dialog"` with `parameters` entries (`name`, the target query `argument` and the authored `from`). A renderer opens the screen over the current one with those values, or refuses with a typed reason; a model without a screen dialog keeps its earlier version and bytes.

## Navigation outlet details

Declare `outlet <name> of navigation [in <slot>]` on a layout, with `logo image "<image>" title "…"` (layout only) and `default <id> title "…" [icon <i>] [target <Module>[.<Feature>] [screen <Screen>]] [slot <n>]`. Nest `item` lines for children. A module's items target only its own module. Stage does not honor the `screen` part; it is not in the UI contract either.

### Logo image

Write a shipped logo as `/assets/<path>`: `/assets/logo.svg` is the file `<model root>/assets/logo.svg`, even when the layout sits in a subfolder. Where the host does not serve model assets (Studio previews show only `data:` logos), embed a `data:` URI instead. A bare `"logo.svg"` or `"/logo.svg"` is an unserved form. Use a PNG, JPG, JPEG, GIF, SVG or WebP regular file of at most 5 MiB, match the case of each name, and use no links or empty, dot-prefixed, backslash, colon or percent-escaped segments.

- `PLAY1230` (warning, both compilers): an unserved URL form, an unsafe `/assets/` path or an unsupported extension. `data:`, `http://`, `https://` and an empty image do not warn.
- `PLAY1231` (warning, C# host only): when the CLI, MCP server or workspace opens the model root, a referenced asset is missing, has a case mismatch, crosses a link, is not a regular file, exceeds 5 MiB or cannot be inspected. Syntax-only checks do not see asset files.
