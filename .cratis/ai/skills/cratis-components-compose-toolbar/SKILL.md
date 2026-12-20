---
name: cratis-components-compose-toolbar
description: Use when building a tool palette beside a canvas or editor with Cratis Components — selectable tools and modes, grouped or mode-dependent tool sets, folders, fan-outs, drawers of insertable items, draggable tools, or tools contributed by features mounted elsewhere — or when grouping a screen's actions in a keyboard-navigable row. Not for page commands over a list (use cratis-components-display-list) or for placing and moving items on the surface itself (use cratis-components-build-canvas).
compatibility: Requires react and @cratis/components.
---
<!-- cratis-ai-managed: skills/cratis-components-compose-toolbar/SKILL.md -->

# Compose a canvas tool palette

## Contents

- What a Toolbar is
- When to use it
- How it behaves at runtime
- Default path
- Capability catalog
- Pitfalls

## What a Toolbar is

`Toolbar` is the Cratis Components tool palette for canvas-style interfaces such as drawing, diagramming or layout editors. Users pick a tool or mode (Select, Draw) or fire a one-off action (Undo). It also serves on its own, without a canvas, as one keyboard-navigable row or column of a screen's icon actions. The family is a set of flat sibling components, each imported on its own; `Toolbar` has no compound members. It renders plain DOM with the toolbar role and has no canvas or Pixi dependency.

The toolbar owns presentation, keyboard focus and opening or closing panels. The application owns the rest: which tool is selected, what a click does, and what a drop inserts.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. Cratis Components is React-only, so only the TypeScript reference has a binding; in any other stack, build the toolbar in the React frontend instead. Tool, mode and slot names (Select, Draw, Undo, editor-tools) are illustrative.

## When to use it

| Need | Use |
|---|---|
| Tools or modes beside a canvas or editor surface | `Toolbar` (this skill) |
| Icon actions or on/off toggles for a screen's view (zoom, undo, show grid) | `Toolbar` with one-off buttons, and `active` only on the toggles |
| A standalone, keyboard-navigable row of labeled screen commands (Save, Export) | `ActionMenubar` from the Components Common area: one labeled button per action, the same three focus modes; see `cratis-components-choose-control` |
| Page commands such as Add or Edit over a list | the page's built-in action bar (`cratis-components-display-list`) |
| Contextual actions next to one selected item (copy, delete) | `FloatingToolbar`: [floating toolbar](references/floating-toolbar.md) |
| Placing, moving or zooming items on the surface | `cratis-components-build-canvas` |
| Clusters that users move between with arrow keys | one `Toolbar` containing several `ToolbarGroup`s |
| Palettes for separate tasks, each with its own name and arrow-key scope | separate `Toolbar` instances, laid out with your own CSS |
| A tool set that changes with the editing mode while shared tools stay | `ToolbarSection` with one `ToolbarContext` per mode |
| Less-used tools behind one trigger | `ToolbarFolder` (grid or labeled list) or `ToolbarFanOutItem` (a strip opening in one of four directions) |
| A labeled, data-driven catalogue of insertable items | `ToolbarFolder` with the drawer presentation |
| A feature mounted elsewhere supplies tools or screen actions | slots: `ToolbarSlotProvider` + `ToolbarSlot`, hosted by a group, a context or a `ToolbarLayout` |

## How it behaves at runtime

**Selection is application state.** The toolbar neither stores nor toggles a selection. Pass `active` to each tool from your own state: true or false sets `aria-pressed` and marks the selected tool with `data-selected`, while omitting it leaves an ordinary action button with no `aria-pressed`. Pass false, not nothing, to unselected members of a selection set. Arrow keys move focus; only your click handler changes the mode.

**Names and tooltips.** The required `title` on a button or folder, or `tooltip` on a fan-out, is both the accessible name and the tooltip shown on hover and keyboard focus. Name the tool, not its visible content: a `text` button showing "120%" is still announced by its title. Tooltips appear after a short delay, to the right unless `tooltipPosition` says otherwise, whatever the orientation. They are disabled on hidden tools and on a trigger whose panel is open. Name the toolbar itself with `aria-label` or `aria-labelledby`, or it falls back to a generic "Tools".

**Three button presentations.** In the toolbar, a fan-out or a grid folder, a button is a compact square showing its `icon` (or its `text`, when non-empty) with a floating tooltip. In a list-mode folder it is a full-width row, and in a drawer a labeled tile. Rows and tiles show the icon with the `title` as visible text, and ignore `text` and `tooltipPosition`.

**Keyboard navigation.** `focusMode` chooses the policy:

| Mode | Behaviour |
|---|---|
| `ToolbarFocusMode.Arrows` (default) | Arrow keys and Home/End move focus; every tool keeps its own Tab stop. |
| `ToolbarFocusMode.SingleTabStop` | The toolbar's own tools share one Tab stop (WAI-ARIA toolbar pattern); arrows move within it. |
| `ToolbarFocusMode.None` | No arrow or Home/End handling; native Tab only. |

Arrows follow the orientation (Up/Down, or Left/Right reversed in right-to-left layouts), and Home/End jump to the ends. Navigation skips disabled, hidden and inert tools and does not wrap. Under `SingleTabStop`, buttons, panel triggers and drawer tiles share the stop, which returns to the last focused tool. Inputs, custom widgets, portalled tools, nested toolbars and tools with an explicit tab index keep their own stops.

A disabled drawer tile stays focusable so its reason can be read, but arrows always skip it, and under `SingleTabStop` Tab skips it too. Keep `Arrows` when users must learn why an item is unavailable. A button disabled through its root part is not focusable at all.

**Panels (folder, fan-out, drawer).** Clicking the trigger toggles the panel without moving focus, and a closed panel is inert and hidden from assistive technology. Dismissal is separate from navigation and works in every focus mode, `None` included: Escape anywhere on the page closes an open panel and returns focus to its trigger, and a pointer press outside closes it. Compact folder panels and fan-outs open in their fixed direction and never flip, so point them away from the screen edge the palette sits against. A drawer prefers its side (below a horizontal toolbar) but is not guaranteed it: it flips, slides or scrolls to stay in the viewport.

Complete rules: [runtime behaviour](references/behavior.md).

**Contexts.** `ToolbarSection` shows the `ToolbarContext` whose `name` equals `activeContext`: the first when it is omitted, none when nothing matches. Inactive contexts stay mounted and keep their component state, but they are inert and `aria-hidden` with tooltips disabled. The section does not move focus when the mode changes. If the change hides the focused tool, move focus yourself.

**Slots.** `ToolbarSlot` renders nothing: while mounted, it registers its children under a name with the nearest `ToolbarSlotProvider`, and unmounting withdraws them. A `ToolbarGroup` or `ToolbarContext` with a `slotName` renders its own children first, then the contributions in ascending `order`; a `ToolbarLayout` with a matching `name` *replaces* its fallback with them. Hosts render contributions as a list, so give each a stable key unique within the slot, or state and focus pass to a neighbouring tool when a contributor leaves or reorders.

**Drag and drop.** Dragging uses native HTML5 drag. A button's `data`, or a tile's `payload`, travels as JSON in the `application/json` entry with the copy effect. The drop surface allows the drop and then parses and validates the JSON; the toolbar never validates or inserts. Native drag has no keyboard path, so every drag must also be possible by activation.

**Motion.** Toolbar, folder, fan-out, context and slot transitions are switched off under `prefers-reduced-motion: reduce`.

## Default path

1. Load the Components stylesheets once at the application root: the tokens first, then the aggregate styles (or the base styles followed by the Toolbar area styles), then optionally the theme; see Imports and styles in your language reference. `CratisComponentsProvider` is optional here. It supplies localized fallback labels and the drawer close icon (see `cratis-components-theme-application`).
2. Render one `Toolbar` per palette. Give it an `aria-label` and an `orientation` that matches where it sits (vertical by default).
3. Add one `ToolbarButton` per tool with a `title`, an `icon` element (hidden from assistive technology when decorative) and an `onClick` that updates application state. For a mode tool, derive `active` from the selected id; omit it on a one-off action.
4. Cluster related tools with `ToolbarGroup`, setting the toolbar's orientation on every group, or use `ToolbarSeparator` with the same orientation inside one pill.
5. On a horizontal palette along the top, set `tooltipPosition` to bottom on every compact trigger, including tools inside fan-outs and grid folders; nothing inherits it.
6. Keep the default `Arrows` focus mode. Switch to `SingleTabStop` when the whole palette should be one Tab stop and no drawer holds disabled items whose reasons users must reach.
7. Verify by keyboard and pointer. Tab reaches the palette and arrow keys move along its axis. The selected tool announces as pressed, and every drag has a click equivalent. Each folder and fan-out opens away from the screen edge the palette sits against, and Escape closes it back to its trigger. For slots, mount and unmount each contributing feature: its tools appear in `order` and leave with it, while the remaining tools keep their state and focus.

See Default palette, Horizontal palette and Mode-dependent tools in your language reference; it routes on to the composition and props topics.

## Capability catalog

Unless stated, every component accepts `pt`, typed stable-part attributes merged onto its elements. Prefer `pt` and the `data-cratis-part` hooks over class names, which can change.

### Toolbar

| Prop | What / when |
|---|---|
| `children` | Tools, groups, separators, sections, layouts, folders and fan-outs. |
| `orientation` | `'vertical'` (default) or `'horizontal'`; sets the arrow-key axis and `aria-orientation`. |
| `focusMode` | `ToolbarFocusMode.Arrows`, `SingleTabStop` or `None` (see Keyboard navigation). `ToolbarFocusMode` is also exported from the Common area, and `ActionMenubar` accepts it too. |
| `aria-label` / `aria-labelledby` | Accessible palette name; required in practice when a screen has several palettes. |
| `draggable` | Default drag setting inherited by child buttons; off by default. |
| `onItemDragStart(data, event)` | Receives drags from its buttons (their `data`) and from drawer tiles (their `payload`). |
| `className`, `pt.root` | Root styling and attributes (part `root`). |

A `ToolbarGroup` placed directly inside a `Toolbar` removes the toolbar's own background, border and padding; each group then draws its own pill.

### ToolbarButton

| Prop | What / when |
|---|---|
| `title` | Required; accessible name and tooltip text, and the visible label of a list row or tile. |
| `icon` | `Icon`: a React node (preferred) or a complete icon-font class string; Components installs no icon font. |
| `text` | Non-empty text replaces the icon on a compact button, for example a live zoom percentage; rows and tiles ignore it. |
| `active` | Selection state from your app; drives `aria-pressed` and `data-selected`. |
| `onClick` | Activation (click, Enter, Space). |
| `tooltipPosition` | `'top'`, `'right'` (default), `'bottom'` or `'left'`; compact buttons only. |
| `draggable` | Overrides the toolbar's default; `false` opts one button out. |
| `data` | JSON-serializable drag payload. |
| `onDragStart(data, event)` | Runs before the toolbar's `onItemDragStart`. |
| `className`, `pt.root` / `pt.icon` / `pt.label` | Parts `button`, `icon`, `label`. There is no `disabled` prop: set `disabled` through `pt.root`, and navigation skips the tool. `pt.root` can override `tabIndex` or `aria-pressed`; the latter changes only the announcement, not the state or visual. |

### ToolbarSeparator

| Prop | What / when |
|---|---|
| `orientation` | The *palette's* direction (default vertical); the rule is drawn across it. It renders the separator role with the perpendicular `aria-orientation` and is not focusable. |
| `pt.root` | Part `toolbar-separator`. |

### ToolbarGroup

| Prop | What / when |
|---|---|
| `children` | The group's own tools. |
| `orientation` | Default vertical; *not* inherited from the toolbar. |
| `slotName` | Makes the group a slot host: contributions follow its own children. |
| `pt.root` / `slot` / `incoming` / `outgoing` | Parts `toolbar-group`, `toolbar-slot`, `toolbar-slot-incoming`, `toolbar-slot-outgoing`. |

A group is visual only. It renders without an ARIA grouping role and does not manage selection.

### ToolbarSection and ToolbarContext

| Prop | What / when |
|---|---|
| `ToolbarSection.children` | Required; the `ToolbarContext` elements, each a direct child. |
| `ToolbarSection.activeContext` | Name of the context to show; first context when omitted. |
| `ToolbarSection.orientation` | Default vertical; set `'horizontal'` inside a horizontal toolbar. |
| `ToolbarSection.pt.root` / `pt.context` | Parts `toolbar-section`, `toolbar-context`. |
| `ToolbarContext.name` | Required identifier matched by `activeContext`. |
| `ToolbarContext.children` | Required; the tools shown while the context is active. |
| `ToolbarContext.slotName` | Makes the context a slot host; contributions are reachable only while the context is active. |

`ToolbarContext` has no `pt` and renders nothing itself; the section keeps only direct child elements with a string `name`, so keep shared tools outside it and give each context a unique name.

### ToolbarFanOutItem

| Prop | What / when |
|---|---|
| `icon`, `tooltip` | Required; `tooltip` names the trigger and the panel. |
| `children` | Required; tools in the strip. |
| `fanOutDirection` | `'right'` (default), `'left'` (toolbar on the right edge), `'up'` or `'down'`; fixed, never flipped. |
| `tooltipPosition`, `className` | As on buttons. |
| `pt.root` / `trigger` / `panel` | Parts `fanout-root`, `fanout-trigger`, `fanout-panel`; the parts type is `ToolbarFanOutParts`. |

### ToolbarFolder

| Prop | What / when |
|---|---|
| `icon`, `title` | Required; `title` names the trigger and a compact panel. |
| `children` | Tools in the panel. |
| `folderDirection` | `'right'` (default) or `'left'`; fixed for a compact panel, the preferred side for a drawer beside a vertical toolbar. |
| `mode` | `ToolbarFolderMode`, compact panels only: `'grid'` (default; icon-only tools) or `'list'` (one column of icon-plus-title rows). A drawer always shows tiles. |
| `maxColumns` | Caps the columns of a compact grid or a drawer (otherwise the square root of the item count, rounded up); a drawer applies it in either mode, a compact list ignores it. Defaults to 5, or 3 in a drawer. |
| `presentation` | `ToolbarFolderPresentation`: `'compact'` (default) or `'drawer'`. |
| `tooltipPosition` | The trigger's tooltip only; child buttons keep their own. |
| `className` | Root styling. |
| `pt.root` / `trigger` / `panel` | Parts `toolbar-folder`, `toolbar-folder-trigger`, `toolbar-folder-panel`. |

Drawer-only props (with `presentation` set to drawer):

| Prop | What / when |
|---|---|
| `items` | `ToolbarDrawerItem[]` rendered as tiles in the supplied order, before any child tiles, without filtering. |
| `heading` | Visible heading that names the panel; defaults to `title`, which stays the trigger's name. |
| `closeLabel` | Name of the close button, which closes and returns focus to the trigger; falls back to `messages.toolbar.closeDrawer`, then "Close". The mark is the provider's `close` icon (× by default). |
| `onActivate(item)` | Tile click, Enter or Space, with the unchanged `payload`; your app inserts or selects. |
| `onItemDragStart(item, event)` / `onItemDragEnd(item, event)` | Tile drag start and end, with the original item. |
| `draggable` | Whether catalogue tiles drag; on by default. |
| `closeOnInsert` | When on, an activation (focus returns to the trigger) or a completed drop closes the drawer; a cancelled drag leaves it open. Off by default. |
| `pt.drawerHeader` / `drawerTitle` / `drawerClose` / `tile` / `tileIcon` / `tileLabel` | Parts `toolbar-folder-header`, `-title`, `-close`, `-tile`, `-tile-icon`, `-tile-label`. |

`ToolbarDrawerItem` has `id` (stable identity), `title` (tile label and accessible name), `icon`, `payload` (anything; JSON-serializable if dragged), and optional `disabled` with `disabledReason`. A disabled tile carries `aria-disabled`, neither activates nor drags, and shows its reason as a native tooltip and accessible description; see Keyboard navigation for when the keyboard can reach it.

Child buttons in a drawer use their own `onClick` and `onDragStart`; the folder's callbacks and `closeOnInsert` do not apply to them. Tile titles wrap and clamp to two lines, with the full title kept as the accessible name.

### Slots and layout

| API | What / when |
|---|---|
| `ToolbarSlotProvider` `children` | Required; the subtree holding both the toolbar and every contributing feature. |
| `ToolbarSlot` `slotName` | Required; the name the children register under. |
| `ToolbarSlot` `children` | Required; the contribution, keyed stably and uniquely within the slot. |
| `ToolbarSlot` `order` | Position among contributors, lower values first; defaults to 0. |
| `ToolbarLayout` `name` | Required; the slot name this transparent region renders. |
| `ToolbarLayout` `children` | Fallback while no contribution is registered; omit it for a region that stays empty until a feature contributes. |
| `ToolbarLayout` `orientation` | Default vertical; match the toolbar. |
| `ToolbarLayout` `pt.root` / `slot` / `incoming` / `outgoing` | Parts `toolbar-layout` and the slot parts. Content changes cross-fade. |

Use a group or context host to append buttons; use `ToolbarLayout` when a feature supplies whole groups, sections and separators. Keep shared tools outside the layout.

### Hooks, types and configuration

- `useToolbarSlot(slotName)` is the only exported hook. It returns a slot's contributions in `order` for a custom host, as a stable array until that slot changes and empty without a provider or registrations. Render the array as it is, so the contributors' keys survive.
- Every component exports a `<Component>Props` type, and those with parts also export a `<Component>Parts` type. Also exported: `ToolbarSlotProviderProps`, `ToolbarFolderMode`, `ToolbarFolderPresentation` and `ToolbarDrawerItem`.
- Provider configuration: `messages.toolbar.label` replaces the "Tools" fallback name, `messages.toolbar.closeDrawer` the fallback close label, and `icons.close` the drawer close mark.
- State attributes for CSS and tests (`data-active`, `data-selected`, `data-open` and more), every prop's type and each `pt` part's element are in your language reference's props topic.

## Pitfalls

- In a horizontal toolbar, set `orientation` on every group, section, separator and layout too; each defaults to vertical.
- Once groups sit directly in the toolbar, a button placed beside them has no pill. Put every tool in a group.
- A `ToolbarContext` outside a `ToolbarSection`, or wrapped in a fragment or component inside one, never renders.
- A `ToolbarSlot` outside the host's provider never reaches the host, and no error is raised.
- A mounted `ToolbarSlot` with empty children still suppresses a layout's fallback. Unmount the contributor to restore the fallback.
- Inline slot children re-register on every render of the contributor. Memoize large contributions that rarely change.
- Drop targets receive a JSON copy, so functions and class behaviour are lost. Validate it when the surface also accepts other drops.
- Handle a drawer tile drag in the folder's or the toolbar's drag callback, not both.
- `closeOnInsert` reacts to the browser's drop effect, which does not confirm that your app inserted anything.
- Never make drag the only path. Wire activation (`onClick` or `onActivate`) to the same operation, and let the drag path add only the drop position.
