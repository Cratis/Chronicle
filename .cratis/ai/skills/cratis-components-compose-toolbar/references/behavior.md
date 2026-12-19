<!-- cratis-ai-managed: skills/cratis-components-compose-toolbar/references/behavior.md -->
# Toolbar runtime behaviour in detail

## Contents

- Keyboard navigation
- Disabled tools
- Panels
- Panel placement
- Contexts
- Slots
- Drag and drop

## Keyboard navigation

`focusMode` on the `Toolbar` decides how the keyboard moves between tools. `Arrows` (the default) adds arrow and Home/End navigation and leaves every tool its own Tab stop. `SingleTabStop` gives the toolbar's own tools one shared Tab stop, the WAI-ARIA toolbar pattern, with arrows moving inside it. `None` adds no navigation keys, so only native Tab moves focus.

- A vertical toolbar uses Up/Down. A horizontal toolbar uses Left/Right, reversed in right-to-left layouts.
- Home and End go to the first and last available tool in DOM order.
- Navigation skips tools that are disabled (natively or through `aria-disabled`), hidden or inert, and stops at the ends without wrapping.
- Presses with a modifier key and IME composition are ignored.
- A tool's own key handler cancels toolbar navigation by preventing the default or stopping propagation.

With `SingleTabStop`, buttons, folder and fan-out triggers, and drawer tiles share the stop. It starts at the first available tool and returns to the last focused one. If that tool becomes disabled, hidden or removed, the first available tool takes its place. Arrow keys reach tools in open folder and fan-out panels within the same stop.

Some controls keep their own Tab stops and their own arrow and Home/End behaviour: inputs, sliders, selects and custom widgets you add, tools rendered through a portal, and tools inside a nested toolbar. An explicit tab index on a button root or a panel trigger opts that tool out of the shared stop. A value of 0 or more keeps it in arrow navigation; -1 removes it from both Tab and arrows.

## Disabled tools

A button disabled through its root part is natively disabled: it is not focusable and every mode skips it.

A disabled drawer tile is different. It carries `aria-disabled` and stays focusable so its reason, the native tooltip and accessible description, can be read. Its reachability depends on the focus mode:

| Mode | Tab | Arrows |
|---|---|---|
| `Arrows` | reaches it | skip it |
| `SingleTabStop` | skips it while any other tool holds the stop | skip it |
| `None` | reaches it | not handled |

When users must learn why an item is unavailable, keep `Arrows`. Under `SingleTabStop`, a keyboard user cannot reach the reason.

## Panels

Folders, fan-outs and drawers share one panel model:

- Clicking the trigger toggles the panel. Opening does not move focus or activate anything.
- The trigger exposes `aria-expanded` and `aria-controls`.
- A closed panel is inert and `aria-hidden`, so its tools leave keyboard navigation and assistive technology.
- Activating a tool in a compact folder or fan-out does not close the panel. A drawer closes on activation only with `closeOnInsert`, or through its close button, which returns focus to the trigger.

Dismissal is separate from navigation and works in every focus mode, `None` included. While a panel is open, Escape anywhere on the page closes it, stops that key press from propagating and returns focus to the trigger, even when focus was elsewhere. A pointer press outside the panel closes it without moving focus.

## Panel placement

Compact folder panels and fan-outs open in their fixed direction (`folderDirection`, `fanOutDirection`). They never flip or move to stay on screen, so point them away from the viewport edge the palette sits against: `'left'` for a palette on the right edge, `'down'` or `'up'` for a fan-out on a horizontal palette along the top or bottom. A compact folder opens beside its trigger even in a horizontal toolbar, so on a top or bottom palette prefer a fan-out or a drawer.

A drawer measures itself. Its preferred side is toward `folderDirection` beside a vertical toolbar, and below a horizontal toolbar. That side is not guaranteed:

1. When the drawer does not fit on the preferred side, it flips to the opposite side if that side fits or has more room.
2. It slides along the toolbar to stay inside the viewport.
3. When it fits on neither side, it moves back over the toolbar rather than leave the viewport.
4. A drawer larger than the viewport is bounded by it, and its content scrolls.

Placement is recomputed when the drawer opens and when the window resizes. The panel reports its side in `data-side`.

## Contexts

A mode switch fades the outgoing context out, animates the section to the size of the incoming tool set and fades the incoming context in; the section reports `data-transitioning` meanwhile. Inactive contexts stay mounted, so component state such as a draft or an open folder survives a switch. Reset it yourself as part of changing modes when it should not. An inactive context is inert and hidden from assistive technology, with tooltips disabled. The section never moves focus. When a switch hides the focused tool, move focus to a control that stays visible, such as the mode switcher.

## Slots

- `ToolbarSlotProvider` is an isolated registry, and the nearest provider owns a contribution. Sharing a slot name does not connect separate providers, and a `ToolbarSlot` without a provider is dropped without an error.
- `ToolbarSlot` renders nothing. It registers its children under a name when it mounts, unregisters when it unmounts and refreshes its registration after every render. Hosts update when the content reference or `order` changes, so inline children notify hosts on every render of the contributor.
- A host does not need to exist when the slot registers; a matching host in the same provider renders the content later.
- `ToolbarGroup` and `ToolbarContext` with a `slotName` render their own children first, then the contributions in ascending `order`. A context's contributions are reachable only while it is active.
- `ToolbarLayout` with a matching `name` *replaces* its fallback children with all contributions. A mounted slot with empty children still counts as a contribution.
- Two hosts with the same name in one provider both render the contributions; use distinct names for regions that should hold different tools.
- Contribution changes cross-fade. The outgoing content stays briefly, hidden and inert, while the new content fades in.

Hosts render the contributions as a list in `order`. Each contribution is matched to its rendered component by the key its contributor gave it. Without a stable key that is unique within the slot, removing a contributor or changing an `order` hands one tool's component state (an open folder, for example) and keyboard focus to the tool that takes its position. A custom host that reads `useToolbarSlot` must render the array as it is, never wrapped in index-keyed elements.

## Drag and drop

Dragging uses native HTML5 drag. A draggable button writes its `data`, serialized as JSON (`null` when absent), to the `application/json` entry of the drag data with the `copy` effect. The button's own drag callback runs before the toolbar's, and both receive the original value.

A drawer tile serializes its item's `payload` the same way. The folder's tile callback receives the item, then the toolbar's callback receives the payload. A tile drag marks the drawer with `data-dragging` without closing it. With `closeOnInsert`, a drag that ends with a drop effect other than none closes the drawer without restoring focus; a cancelled drag leaves it open.

The drop surface must allow the drop in its drag-over handler, then parse and validate the JSON when the drop arrives. The toolbar never validates or inserts. Native drag has no keyboard path and varies on touch devices, so every drag must also be possible by activation.
