---
name: cratis-components-theme-application
description: Use when wiring Cratis Components CSS (tokens, structural styles, baseline theme, per-area sheets, Designsystemet bridge), branding or replacing the palette through `--cratis-*` tokens, switching light/dark or theming a subtree, styling component parts, configuring `CratisComponentsProvider` (locale, messages, icons, router, dialog header actions, toaster, overlay container) selecting a renderer adapter, or authoring one for another design system. Not for keyboard and ARIA semantics (`cratis-components-accessibility`), raising toasts or busy feedback (`cratis-components-coordinate-feedback`), choosing which control to render (`cratis-components-choose-control`), or upgrading an application across a Components major (its migration profile, such as `cratis-migrate-components-3-to-4`, with `cratis-platform-upgrade-application` for versions and order).
compatibility: Requires @cratis/components and a CSS bundler that resolves package imports.
---
<!-- cratis-ai-managed: skills/cratis-components-theme-application/SKILL.md -->

# Apply a Cratis Components theme

## Contents

- How it works
- Default path
- Choose who owns appearance
- Capability catalog
- Rules
- Verify
- Related skills

Cratis Components splits appearance into three package stylesheets and one runtime provider. `tokens` declares the semantic `--cratis-*` CSS variables with light defaults. `styles` holds component structure and interaction-state rules. The optional `theme` adds document colors, dark mode, forced-colors values and themed subtrees. `CratisComponentsProvider` carries locale, labels, icons, routing, dialog header actions, the toast region and renderer selection. It loads no CSS. Product styling goes through tokens and stable parts, never through internal markup.

Read `references/<language>.md` for the project's SDK (Node server `package.json` → typescript); only the project's languages are installed. Cratis Components is React-only, so its imports and examples are in the typescript reference whatever SDK the backend uses. Language-neutral references: [tokens](references/tokens.md) (every `--cratis-*` variable), [palette](references/palette.md) (selector blocks for palette overrides), [parts](references/parts.md) (every stable part and its states), [renderer adapters](references/renderer-adapters.md) (adapter coverage and setup) and [localization](references/localization.md) (read for UI language, label translations and formats). Names in examples are illustrative.

Major upgrades: see `cratis-platform-upgrade-application` for the migration profile.

## How it works

- **Tokens are unlayered variables.** `tokens` declares light defaults on `:root`. Write overrides outside cascade layers. Selector specificity decides which value wins, then source order. A `var()` resolves where the `--cratis-*` variable is declared, so changing a brand variable on a nested element does not update an inherited Cratis token. Redeclare the `--cratis-*` mapping on that element.
- **Structure lives in cascade layers.** `styles` and `styles/base` declare `@layer cratis-theme, cratis-components, cratis-utilities`. Component rules go in `cratis-components`. Internal utilities (prefixed `cratis:`) go in `cratis-utilities`. Unlayered product CSS beats all three for normal declarations. The first `@layer` ordering statement fixes the order, and later declarations never reorder it.
- **The baseline theme is driven by selectors.** It needs no provider option or wrapper class. Without a scheme class it follows `prefers-color-scheme`. `cratis-dark` on the root forces dark. `cratis-light` forces light and wins when both classes are present. Removing `cratis-dark` returns to the system preference, not to light. `.cratis-theme` on an element gives that subtree its own token values and foreground/background. Under `forced-colors: active` the theme maps key tokens to system colors.
- **The provider re-resolves configuration when `value`, `messagePacks` or `dialogHeaderActions` changes.** It deep-merges `value` over the default configuration (`en-US` and English labels; it holds no icons). An invalid `locale` falls back to `en-US` (a valid `formatLocale` still applies); the resolved configuration keeps the string you passed. Icons resolve per site: component icon prop, then provider icon, then the glyph that call site draws itself. A nested provider does **not** inherit the outer `value`; it merges its own `value` over the defaults. Renderer layers, `overlayEnvironment` and `rendererSetup` do inherit through nesting; `libraryMode` and `rendererFallback` do not.
- **Renderer slots are narrow.** Without `library`, the built-in renderer draws everything: semantic native HTML, with React Aria used internally. An adapter replaces only the slots it declares: nine presentation slots, plus any atomic slots it declares. Components keeps its forms, tables, dialogs and pages. Undeclared slots use the built-in implementation by default; with `rendererFallback` set to `throw`, rendering on an undeclared slot fails instead.

## Default path

1. Install the peers (Install prerequisites in your language reference). Create one local stylesheet with the package imports in this order: `@cratis/components/tokens`, `@cratis/components/styles`, then `@cratis/components/theme` for the Cratis baseline. Import that file once from the application entry.
2. Mount one `CratisComponentsProvider` at the application root. Put it inside Arc's provider when you use Arc-bound components (command dialogs, data pages, query tables); it reads no Arc configuration. Put it inside the router when you pass `router`. Set `locale`. When the app uses Arc's locale, mount `ArcComponentsProvider` instead ([localization](references/localization.md)). Add `messages` or `icons` only for product wording or iconography. Keep a large `value` object stable (module-level or memoized). Pass `toaster` to mount the single app-wide toast region. If the app uses Arc's shared confirmation or busy-indicator dialogs, also mount their host once at the root (see `cratis-components-coordinate-feedback`); without it they resolve `Cancelled` silently.
3. Choose the scheme. Either leave it to the system preference, or toggle `cratis-dark` / `cratis-light` on the document element. When switching, remove the previous class.
4. To brand the app, override tokens in an unlayered product stylesheet loaded after the package imports. Repeat the baseline scheme selectors inside `@media (forced-colors: none)`; the blocks are in [palette](references/palette.md). A plain class rule on a `.cratis-theme` element loses to its scheme selectors.
5. To treat one instance differently, pass a class through `pt` to a named part. For a product-wide treatment, write CSS on `[data-cratis-part='…']` scoped to a component or product class.
6. Run the checks in Verify.

## Choose who owns appearance

| Situation | Imports | You own |
| --- | --- | --- |
| New app with the Cratis look | `tokens`, `styles`, `theme` | Scheme choice; intentional brand tokens only |
| Brand colors on the baseline | Same, then product overrides that match the theme selectors | Contrast of every overridden pair in each scheme |
| Product design system owns everything | `tokens`, `styles`, then product `--cratis-*` mappings; omit `theme` | Full palette, mode selector, `color-scheme`, document colors, focus, contrast, forced colors, reduced motion |
| Digdir Designsystemet host | Designsystemet CSS and theme, `tokens`, `themes/designsystemet`, `styles`; never `theme` | `data-color-scheme` / `data-size`; document font family; contrast of the generated theme |
| Embedded surface with its own scheme | `tokens`, `styles`, `theme` | `cratis-theme` plus `cratis-dark` or `cratis-light` on the subtree |
| Few surfaces, CSS size matters, or lazily loaded specialist surfaces | Replace `styles` with `styles/base` plus one area sheet per mounted surface | An entry for every mounted surface |
| Vendor look for primitives | Any row above plus a renderer adapter | Vendor peers, provider, theme CSS and license |
| Vendor grid or editing model | Any row above plus the vendor's own components | Wiring Arc contracts to vendor components; vendor overlays and z-index, configured independently |

## Capability catalog

### Stylesheet entry points

- `@cratis/components/tokens`: semantic `--cratis-*` variables with light defaults on `:root`. Always load first.
- `@cratis/components/styles`: structure for the whole library, internal utilities and the layer order. This is the default. It has no reset, no Tailwind Preflight and no token copies.
- `@cratis/components/styles/base`: internal utilities and the layer order only. Load it once, before any area sheet.
- `@cratis/components/<Area>/styles`: structure for one area, including that area's internal dependencies (PivotViewer includes Filter rules; DataPage includes split-view rules). Areas: `Canvas`, `Chat`, `CommandDialog`, `CommandStepper`, `CommandForm` (`CommandForm/fields` is the same sheet), `Common`, `ConfigurationEditor`, `DataPage`, `DataTables`, `Dialogs`, `Display`, `Dropdown`, `Filter`, `FloatingToolbar`, `IconPicker`, `Localization` (the `Common` sheet; load one), `MarkdownEditor`, `Menu`, `Notifications`, `ObjectContentEditor`, `ObjectNavigationalBar`, `PivotViewer`, `renderer/builtin`, `SchemaEditor`, `TimeMachine`, `Toolbar`. Load the sheets for PivotViewer, Canvas, Chat and TimeMachine with the chunk that mounts them. Each sheet starts with an `Areas:` comment listing its coverage.
- `@cratis/components/theme`: the optional baseline (document and subtree colors, system and explicit dark mode, forced-colors values, `.cratis-theme` subtrees).
- `@cratis/components/themes/designsystemet`: bridge from Designsystemet `--ds-*` variables to `--cratis-*`. Load it after `tokens` and before `styles`, never together with `theme`. It affects the built-in renderer only. The backdrop and z-index tokens keep their `tokens` values.

### Scheme and scope selectors

- `cratis-dark`: forces dark on the root, on a `.cratis-theme` element or on an ancestor of one.
- `cratis-light`: forces light. It wins over `cratis-dark` on the root and keeps ordinary `.cratis-theme` descendants light. An explicit light subtree works under a dark root.
- `cratis-theme`: an independently themed subtree with its own token values.
- `data-color-scheme` (`light`, `dark`, `auto`) and `data-size` (`sm`, `md`, `lg`): Designsystemet bridge only. Set them on `<html>` or any element.
- Without `theme`, `cratis-dark` and `cratis-light` supply no palette; your CSS owns the mode selector.

### Cascade layers

- `cratis-theme`, `cratis-components`, `cratis-utilities` are declared by `styles` and `styles/base`. Area sheets only reopen `cratis-components`.
- If the host has its own layers (for example Tailwind), put the three Cratis names in the host's first `@layer` statement, after reset/base and before product components and utilities. The statement is under Stylesheet entry in your language reference. That statement must be parsed before any stylesheet. Otherwise a utility class passed through `pt` loses to component rules.
- `cratis:`-prefixed classes are internal and are not styling hooks.

### Tokens

- Families: core colors, primary action, status pairs (`info`, `success`, `warning`, `danger`), surfaces and controls, text and highlight, focus, shape/type/size, elevation and backdrop, overlay stacking, and per-component tokens. Every name and optional token is in [tokens](references/tokens.md).
- Primary action: set `--cratis-action-background`, `-hover`, `-active` and `--cratis-action-text` together. Override every status or surface background together with its text.
- Overlay stacking: `--cratis-z-index-dialog` < `-overlay` < `-filter` < `-tooltip` < `-toast`. To fit a host overlay system, move the whole range together. They order Components overlays, including adapter-rendered dialogs and tooltips, but not vendor components you render yourself.
- The token layer does not read `--surface-*`, `--text-color`, `--primary-color` or `--p-*` variables. Assign product values to `--cratis-*` directly.

### Stable parts and state

- `data-cratis-part`: the stable DOM part name on each public component. Target it in CSS and tests, scoped to a component or product class. Copy exact values from [parts](references/parts.md). Most multi-word values are kebab-case (`header-row`); a few components use camelCase values. The same manifest (component → parts → states) ships as importable data and types for typed test selectors; see Parts and pt in your language reference.
- `pt`: a per-instance map from camelCase part key to ordinary HTML attributes. Classes and styles merge with the component's own structure. Named behavior props win over conflicting part attributes. Not every DOM part has a `pt` key (DataTable `header-content`, `sort`, `select-all`; Dialog `busy-scope`); style those with CSS. Some keys differ from the DOM value or take a nested parts map. Wrappers route parts to what they compose: a data page's table, paginator and menubar; a column's filter menu; a stepper dialog's inner stepper versus its outer dialog. The display components (Message, Tag, Chip, Badge, Avatar, Skeleton, ProgressBar, ProgressSpinner) take only a root class. Tooltip's class lands on its trigger; the popup is portalled into the overlay container, so style it with `[data-cratis-part='popup']` (only Tooltip has that part). See Parts and pt in your language reference.
- Canonical state attributes: `data-disabled`, `data-loading`, `data-selected`, `data-open`, `data-invalid`, `data-readonly`, `data-busy`, `data-focused`, `data-pressed`. Each is present only while true, on the parts listed in [parts](references/parts.md). Match by presence (`[data-open]`): most parts emit `'true'`, but adapter-rendered tooltip popups emit an empty value.
- Component-specific attributes: `data-active`, `data-position`, `data-placement` (`center`, `start`, `end` on dialogs), `data-orientation`, `data-size` (the component's own size, such as `normal`, `small`, `large`), `data-severity`, `data-reason` (`failed`, `unauthorized` on a DataTable failure row), and `data-cratis-tooltip-trigger` (added to a tooltip child that already has a part). Do not assume any of these exists on every component.
- A root class on components that accept `className` (for example `Toolbar`): combine it with the `root` part for one-off rules.
- `ptOptions` and `unstyled` are still accepted but have no effect. Never use them.

### Provider configuration

- `value.locale`: the UI language (BCP 47): React Aria texts, announcements and the message pack. Default `en-US`.
- `value.formatLocale`: the regional date and number format. Omit it to follow `locale`.
- `value.catalog`: the translator for Components-owned labels (`t(id, values?)`), one per UI language; see `references/localization.md`.
- `value.messages`: product wording for single Components-owned labels, in thirteen groups. Partial maps merge per key, per-instance props win, and some keys are functions. Groups, keys and resolution order: [localization](references/localization.md).
- `value.icons`: product glyphs for `close`, `remove`, `expand`, `sortAscending`, `sortDescending`, `previous`, `next` and `clear`.
  - The map is partial and merges by name. Each value is used as given, by identity.
  - `null` draws no glyph but keeps the button, its part and its accessible name.
  - Per-component icon props win.
  - An unregistered name draws the glyph that call site supplies itself; the default configuration registers none.
  - Marks that carry parts (such as the ProgressSpinner ring) are not in the vocabulary.
- `value.router`: `navigate(href)` plus an optional `useHref(href)`, so Components links (for example `Breadcrumbs`) use the app router. Without it, links keep native or inherited routing.
- `dialogHeaderActions`: a prop or `value.dialogHeaderActions`; the prop wins. One renderer adds a header action to every `Dialog`, `CommandDialog` and `StepperCommandDialog`. It receives the dialog id, title, whether it is a command dialog and an optional slice location. It returns nothing to hide itself. Per dialog, `headerActions` adds actions first, `hideGlobalHeaderActions` drops the global ones and `sliceLocation` feeds the context.
- `toaster`: `true` mounts the app-wide toast region with defaults (top right). An object sets `position`, `limit`, `timeout`, aria labels and `pt`; see Provider in your language reference. Mount either this or a standalone toaster, never both, because both render the same global queue.
- `value.locales`: deprecated. Use `messages`.
- Read-side helpers (default configuration, pure merge, resolved-configuration hook, icon resolver for product components): Configuration helpers in your language reference.

### Renderer selection and overlays

- `library`: one adapter manifest (`muiUiLibrary`, `primeReactUiLibrary`, `primeReact10UiLibrary`, `designsystemetUiLibrary`). Omit it for the built-in renderer. An ordered array composes last-wins, but arrays and subtree renderer scopes are outside the stable promise. Select the library once at the root; a nested provider with a conflicting library fails with `CRATIS-UI-1006`.
- `libraryMode`: `strict` (default) throws the first manifest diagnostic during render; `degrade` logs manifest diagnostics after mount and continues. Neither catches an error the adapter's own provider throws, such as the PrimeReact adapter's missing-license `CRATIS-UI-1005`.
- `rendererFallback`: `core` (default) uses the built-in implementation for undeclared slots; `throw` makes rendering any component on an undeclared slot fail with `CRATIS-UI-1003`, including selects and date pickers, which no adapter declares. Use it only where the host must reject every undeclared slot.
- `rendererSetup`: adapter-declared boolean attestations only, such as the PrimeReact adapter's `cratis-primereact.license-configured`. Non-boolean values are discarded. Nested providers inherit the map unless they replace it wholesale. Never put credentials, keys, caches or configuration objects in it.
- `overlayEnvironment`: an object whose `getContainer()` returns the element Components portals mount into, or `null`. Some consumers call it during render, including on the server, so it must not assume a DOM. Returning `null` defers the overlay; nothing is silently retargeted. The default returns `document.body` in a browser and `null` without one. Adapter-rendered tooltips and the non-modal `ChatSidebar` and `FilterPanel` use it too. A `FilterPanel` opened inside a modal `Dialog` mounts within that modal.
- Atomic slots (paginator, tooltip, select, date picker, dialog, number input) change only when an adapter declares them. [Renderer adapters](references/renderer-adapters.md) lists coverage, peers, setup and the `CRATIS-UI-1001` to `1009` diagnostics.
- Authoring an adapter is an edge case, for a design system no published adapter covers: a manifest with all nine presentation slots, optional atomic slots, package metadata and a passing conformance run. Your language reference links it.

## Rules

- Load the stylesheets once, from one local CSS file. Never load per component, never load `styles` together with area sheets, and never load area sheets without `styles/base`.
- With `theme`, scheme selectors beat a plain `:root` override. Repeat the baseline selectors, and wrap palette overrides in `@media (forced-colors: none)`.
- Override related tokens together: the action fills with the action text, and every background with its text. Normal-sized text needs at least 4.5:1 contrast in every scheme.
- Never style React Aria class names, `cratis:` utilities or undocumented DOM. Use tokens first, then parts.
- Use one provider at the root and one toast region.
- Pass vendor license keys to the vendor's own outer provider, never to Components.
- An adapter never turns DataTables, DataPage or CommandForm into vendor components.

## Verify

- Open a page with a field, a table and a dialog. Each should have layout, readable text and a visible keyboard-focus indicator.
- Check hover, active, disabled, validation and focus states in each scheme you support: light, dark, themed subtree and forced colors.
- Symptoms:
  - Everything is unstyled: the local CSS file is not imported or bundled.
  - One surface has no layout: its area sheet is missing.
  - Product utilities lose: check the first `@layer` declaration.
  - A brand color disappears in dark mode: compare your selectors with the baseline selectors.
- With an adapter, open a real dialog, menu, tooltip and toast together in the application shell. Check focus return and layer order.

## Related skills

- `cratis-components-accessibility`
- `cratis-components-coordinate-feedback`
- `cratis-components-choose-control`
- `cratis-platform-upgrade-application`
