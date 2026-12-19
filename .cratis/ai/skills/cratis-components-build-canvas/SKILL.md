---
name: cratis-components-build-canvas
description: Use when placing interactive items, sticky notes, labeled regions or conversation panels on a pannable, zoomable Cratis Components Canvas, or when driving its camera, zoom controls or minimap. Not for a tool palette beside the board (use cratis-components-compose-toolbar) or a topic-based chat outside a board (use cratis-components-host-chat).
compatibility: Requires react, @cratis/components, @cratis/arc.react, @cratis/fundamentals and the pixi.js peer.
---
<!-- cratis-ai-managed: skills/cratis-components-build-canvas/SKILL.md -->

# Build an interactive board on a Canvas

## Contents

- What a Canvas is
- When to use it
- How it behaves at runtime
- Default path
- Capability catalog
- Pitfalls

## What a Canvas is

`Canvas` is the Cratis Components infinite board: a surface the user pans and zooms, with content placed at world coordinates. World coordinates are positions on the board before pan and zoom; a world point appears on screen at `world × zoom + pan`, measured from the canvas's top-left corner. The board's own parts come from the `@cratis/components/Canvas` subpath, which also exports the board shapes (`Note`, `Region`) and the on-board conversation kit (`Chat`, `ChatBubble` and their parts).

The canvas owns the camera, gestures, controls and minimap. The application owns the content: item data, positions, sizes, text, selection, membership and persistence. Panning and zooming never change item data, and no shape saves anything or synchronizes it between users.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. The board is built in the React frontend whatever the backend SDK, so its bindings are in the TypeScript reference. Names in examples are illustrative.

## When to use it

| Need | Use |
|---|---|
| Interactive content (buttons, forms, cards) at board positions | `CanvasItem` children (default) |
| Many non-interactive markers | Pixi items: `items` with `renderItem` |
| Custom Pixi drawing beyond one container per item | `onReady` (the Pixi `app` and `world`) |
| Editable sticky notes | `Note` |
| Labeled areas that report what lies inside them | `Region` |
| A conversation pinned beside a board item | `Chat` in a `CanvasItem`, with `ChatBubble` as its marker |
| Chat with topics, outside a board, or without Pixi | `cratis-components-host-chat` |
| Tools or modes beside the board | `cratis-components-compose-toolbar` |
| Contextual actions for one selected item | `FloatingToolbar` from `@cratis/components/FloatingToolbar`, directly inside the item (`cratis-components-compose-toolbar`) |
| Chrome that stays put, or popups that escape the canvas clip | `CanvasOverlay`, `AnchoredOverlay` |

## How it behaves at runtime

**Layers.** DOM content (`children`, normally `CanvasItem`s) is positioned with CSS transforms and keeps ordinary HTML focus and events; Pixi content lives in a shared `world` container; both follow one camera. The subpath loads `pixi.js` on import and always creates a transparent Pixi application, so the optional `pixi.js` peer is required by everything in it, shapes and chat kit included. Keep one resolved copy of Pixi; its types cross the API.

**Size.** The canvas has no intrinsic size: give its root a width and height through `className` or `style`; a root measuring zero at mount gets an 800×600 Pixi surface that does not size the layout.

**Input.** Wheel or trackpad scroll pans; `Ctrl`/`Cmd` + wheel or a pinch zooms toward the pointer (Safari included). A left-button or pen drag pans only from empty background; a middle-button drag pans anywhere. Touch pans with momentum; two fingers pan and zoom. Scrolling over scrollable content inside the board scrolls that content, but zoom gestures always zoom. Gestures over another canvas or a modal dialog are left to it. There is no keyboard pan or zoom.

**Camera.** `initialZoom` and `initialPan` are read once at mount; after that, gestures and the `CanvasHandle` own the camera. `minZoom` and `maxZoom` clamp gestures, the zoom buttons and `smoothPanZoomToWorld`; `initialZoom` is applied as given and the reset button sets exactly 100%, so keep both inside the range. `onTransformChange(zoom, pan)` fires after every applied frame, so keep it cheap. Smooth camera moves share one animation loop with touch momentum: starting one cancels whatever is still running.

**Controls and minimap.** The integrated bar (bottom-left by default) zooms by 1.2× around the viewport center; its middle button shows the percentage and resets to 100% keeping the pan, not to `initialZoom`. The minimap toggle appears only with `showMinimap`; the minimap mounts when opened and draws `minimapItems`, else every mounted `CanvasItem`'s measured bounds, over a 4000×3000 world area by default. The help button appears only with `onHelp`. All are native buttons with English accessible names unless overridden.

**Pixi items.** `items` syncs with the Pixi scene by `id`: a new id calls `renderItem` and places the container at `x`/`y`; an existing id is only moved, so a changed look does not repaint (use a new id, or update the container through `onReady`); a removed id is destroyed. Pixi items have no accessible representation. The canvas renders Pixi only on demand (after item changes and camera frames), so drawing added through `onReady` must request a render after every add, change or removal, or it stays stale until the next camera move.

**Controlled shapes.** `Note` and `Region` own no position, size or text: they render their data prop and report every gesture through callbacks, and the host writes the change back (a slow host sees the shape spring back). A shape does not position itself, so wrap it in a `CanvasItem` at its data's `x`/`y`. Moving, resizing and starting an edit have no keyboard equivalent.

- **Note:** drag to move, eight handles to resize, double-click to edit. Leaving the editor commits: `onTextChange` fires on every blur, even when the text is unchanged; `Escape` leaves without committing. Text auto-fits between 4 and 120 pixels. Text that still does not fit shows an expand button that grows the note visually, not its stored size, until the pointer leaves; `onExpandedChange` reports it.
- **Region:** a press on the title bar selects it (additive with Shift, Meta or Ctrl) and starts a drag. A press on its body bubbles to the host, for rubber-band selection or selecting the region. Double-click the title to rename: `Enter` or leaving the field commits a trimmed, non-blank, changed name, and `Escape` discards. `children` render relative to the region's top-left inside its wrapping `CanvasItem`, so they follow the region when the host moves it; they are visual nesting only, never members.

**Membership and messages.** Shapes also publish local messages through the Arc messenger: the nearest `MessengerScope`, else the Arc root messenger, which exists even without an Arc provider. Only an Arc context configured without a messenger makes them skip publishing; nothing throws. A listener must resolve the same messenger as the board. Messages supplement the callbacks; they are not persistence or collaboration.

| Message | Fields | Published when |
|---|---|---|
| `ItemAddedToRegion` | `regionId`, `itemId` | An identified item's center enters the region, whichever of them moved, resized or mounted. |
| `ItemRemovedFromRegion` | `regionId`, `itemId` | That center leaves the region, including when the item unmounts. |
| `NoteTextChanged` | `noteId`, `text` | A note edit is committed, after `onTextChange`. |
| `ChatMessageAdded` | `chatId`, `text` | A `Chat` that has an `id` sends, after `onSend`. It does not confirm a save. |

Containment is a center-point test, inclusive on all edges, over every `CanvasItem` with an `id` registered on the board, using that item's own `x`/`y` as world coordinates; DOM nesting plays no part. An identified `CanvasItem` placed inside a region's `children` would register region-local coordinates and be misjudged, so render members as world-positioned sibling `CanvasItem`s. The `CanvasItem` wrapping a region must carry the region's id so the region excludes itself. Overlapping regions may each claim an item; exclusivity is the host's decision. A region holds no membership state, and a late subscriber receives no past messages.

**Server rendering.** Pixi starts only in an effect, and `CanvasOverlay` renders nothing during server rendering and hydration.

## Default path

1. Install the `pixi.js` peer within the range Components declares. Load `@cratis/components/tokens` and `@cratis/components/styles` once at the application root (plus `@cratis/components/theme` for the baseline look). With per-area stylesheets, load `@cratis/components/styles/base` once and `@cratis/components/Canvas/styles` (shapes and chat kit included; add `@cratis/components/FloatingToolbar/styles` for `FloatingToolbar`) with the board's code instead; never both. The board needs no `CratisComponentsProvider`.
2. Put the board in the owning feature's slice. Give its wrapper a height, and size the canvas to fill the wrapper.
3. Keep the items in application state, each with a stable id and world `x`/`y`. Render each as a `CanvasItem` with that id as `id` and list key, plus `x` and `y`, containing ordinary controls whose handlers receive the item's id, never its screen position.
4. Keep the integrated controls. Add `showMinimap` when the board outgrows the viewport, and `controlsLabels` in a localized application.
5. Capture the `CanvasHandle` from `onHandleReady`, and bring an item into view with `smoothPanToWorld` at its world center.
6. For notes and regions (see Notes and regions in your language reference), wrap each shape in a `CanvasItem` whose `id`, `x` and `y` come from the shape's data. Update state continuously from `onMove` and `onResize`. Persist on `onMoveEnd`, `onResizeEnd`, `onTextChange` (when the text changed) and `onNameChange`. Raise an expanded note's `zIndex` from `onExpandedChange`.
7. Verify in a browser: after pan and zoom, items move with the board while stored coordinates stay the same; Tab reaches item controls, and activating one hands its id to the handler. With Pixi markers, zoom, then click a marker at its new screen position and confirm the handler receives its id.

## Capability catalog

### Canvas

- `children` — DOM content in the world, normally `CanvasItem`s.
- `items`, `renderItem(item)`, `onItemPointerDown(item, event)` — Pixi items (see Pixi items in your language reference) for dense, non-interactive markers. Each item has `id`, `x` and `y` (`CanvasItemData`); `renderItem` returns a Pixi container.
- `onReady(context)` — the Pixi `app` and `world` (`CanvasContext`) for custom drawing, after initialization; render explicitly after each change to what you drew.
- `initialZoom` (1), `initialPan` (origin) — the starting camera, read once.
- `minZoom` (0.1), `maxZoom` (5) — zoom clamps.
- `onTransformChange(zoom, pan)` — mirror the camera (zoom readout, persisted view).
- `onHandleReady(handle)` — receive the `CanvasHandle`.
- `showControls` — on by default; turn off only when the host supplies equivalent zoom controls.
- `controlsPlacement` — `bottom-left` (default) or `bottom-right`.
- `showMinimap` — add the minimap toggle.
- `minimapWorldWidth`, `minimapWorldHeight` — the world area the minimap represents.
- `minimapItems` — explicit rectangles (`MinimapItem`: `x`, `y`, `width`, `height`, optional `color`).
- `onHelp`, `helpTitle` — add a help button; `helpTitle` wins over `controlsLabels.help`.
- `controlsLabels` (`CanvasControlsLabels`) — localize `toggleMinimap`, `zoomOut`, `resetZoom`, `zoomIn`, `help`.
- `controlsIcons` (`CanvasControlsIcons`) — replace the `toggleMinimap`, `zoomOut`, `zoomIn`, `help` glyphs; names still come from the labels.
- `controlsFollowViewportInsets` — on by default: the bar steps inward by `--canvas-viewport-left`/`--canvas-viewport-right`, set on an ancestor when a host panel overlaps the board; turn off when the host already shifts the canvas.
- `controlsGlassSurface` — a product-owned surface behind the bar; `disableControlsGlass` forces the plain CSS pill when that glass would re-render board content every frame.
- `captureAttributes` (`CanvasCaptureAttributes`) — attribute names (`layer`, `content`, `transformHost`) for a product capture or compositor pipeline.
- `readOnly` — a view-only board: pan and zoom still work, pointer input to content is blocked, and the content layer is inert, so the keyboard cannot reach it either. Portaled content (`CanvasOverlay`, `AnchoredOverlay`, `FloatingToolbar`) lies outside that layer and stays operable: close, disable or unmount it when entering read-only. It is presentation, not write authorization; the server still authorizes every command.
- `backgroundDragPans` — on by default; turn off when the host claims empty-background drag, for example for rubber-band selection. Wheel, middle-button and touch still pan.
- `className`, `style` — size and style the root.
- `--cratis-canvas-minimap-grid-color`, `--cratis-canvas-minimap-item-color` — recolor the minimap grid and items without their own color.

### CanvasHandle

- `smoothPanToWorld(x, y, durationMs?)` — center a world point, zoom unchanged; 600 ms by default.
- `smoothPanZoomToWorld(x, y, targetZoom?, durationMs?)` — center a world point while easing to a zoom (1 by default, clamped).
- `getContainerRect()` — the viewport rectangle, or nothing before mount.
- `getItemBounds()` — the measured world bounds of every `CanvasItem`, for a "fit everything" move.

### CanvasItem

- `x`, `y` (required) — world position.
- `children` (required) — the item's content: ordinary HTML and components.
- `id` — the registry key, required for region membership; separate from the list key and from the id the item's handlers send. Without it the item still counts for the minimap and `getItemBounds`.
- `zIndex` — stacking among items. Each item is its own stacking context, so a descendant's z-index cannot lift it.
- `onSize(width, height)` — the measured size and later changes.

### Overlays

- `CanvasOverlay` — `children` (required), portaled to the document body, outside the canvas clip: fixed chrome or an inspector. Renders nothing during server rendering and the first hydration render.
- `AnchoredOverlay` — a fixed-position portal beside an element on the board, for a menu or picker: `anchorRef`, `open` (renders nothing while closed), `children` (all three required), `side` (`below` by default, `above`, `left`, `right`; flips above/below when there is no room), `align` (`left` by default, `right`, `center`), `gap` (8 pixels). It layers above the nearest dialog, does not follow pan or zoom, and never dismisses itself.

### Note

- `note` (`NoteData`: `id`, `x`, `y`, `width`, `height`, `text`) and `selected` (outline and resize handles) are required, as are `onSelect`, `onMove`, `onResize` and `onTextChange`.
- `onSelect(id, additive)` — `additive` is true when Shift, Meta or Ctrl was held, for multi-select.
- `onMove(id, x, y)` and `onMoveEnd(id)`; `onResize(id, x, y, width, height)` and `onResizeEnd(id)`.
- `onTextChange(id, text)` — the committed text.
- `onExpandedChange(id, isExpanded)` — raise the note above its siblings while it is expanded.

### Region

- `region` (`RegionData`: `id`, `x`, `y`, `width`, `height`, `name`) and `selected` are required, as are `onSelect`, `onMove`, `onResize` and `onNameChange`.
- `onSelect`, `onMove`, `onMoveEnd`, `onResize`, `onResizeEnd` — as for `Note`.
- `onNameChange(id, name)` — the committed rename.
- `children` — visual nesting relative to the region's top-left, following the region when it moves; never members.
- `itemsWithinRegion(regionBounds, items, excludeId?)` — the same containment test over `[id, bounds]` pairs (`RegionContainmentBounds`: `x`, `y`, `width`, `height`, optional `anonymous` to exclude an entry). Returns the contained ids in iteration order, for checks outside the messages.

### Conversations on the board

`Chat` is the board's conversation panel, usually inside a `CanvasItem` beside the item it discusses, with a `ChatBubble` avatar marker inside a host button that opens it. It requires `messages`, `onSend(text)` and `onClose`, and never appends a sent message itself: the host records it and feeds it back. Options cover title, floating or docked variant, mentions, typing authors, one-per-person reactions, a "turn into an action" button, failed agent turns, avatar URLs and labels. `onSend` receives text only; when a send must carry mentioned identities, compose the kit's `ChatComposer`, whose `onSend` also reports them. The [conversation kit catalog](references/conversation-kit.md) lists every option, data shape, label and kit part. The topic-based chat (`cratis-components-host-chat`) has a different message type and send callback; never mix the two.

### Standalone controls and minimap

Only for a product that composes its own chrome with `showControls` off, driving the camera through `CanvasHandle`:

- `CanvasControls` `getZoom`, `onZoomIn`, `onZoomOut`, `onZoomReset` (required) — read the zoom for the percentage (polled every 200 ms, so gestures never re-render) and perform the three camera actions.
- `CanvasControls` `showMinimapToggle` — add the toggle; the controls then mount a `CanvasMinimap` while it is open.
- `CanvasControls` `minimapRef` — the handle of that minimap; call its `update` on every camera change.
- `CanvasControls` `minimapWorldWidth`, `minimapWorldHeight`, `minimapItems` — passed to that minimap.
- `CanvasControls` `onMinimapPan(pan)` — the pan a minimap click or drag requests; apply it to the camera.
- `CanvasControls` `placement` — `bottom-left` (default) or `bottom-right`.
- `CanvasControls` `onHelp`, `helpTitle` — a help button, rendered only with `onHelp`; `helpTitle` wins over `labels.help`.
- `CanvasControls` `labels`, `icons` — as `controlsLabels` and `controlsIcons` on `Canvas`.
- `CanvasControls` `followViewportInsets`, `glassSurface`, `disableGlass` — as `controlsFollowViewportInsets`, `controlsGlassSurface`, `disableControlsGlass` on `Canvas`.
- `CanvasControls` `contentCaptureAttribute` — an attribute name placed on the glass content for a capture pipeline.
- `CanvasMinimap` `worldWidth`, `worldHeight` — the represented world area, 4000×3000 by default, drawn into 180×120 pixels.
- `CanvasMinimap` `items` — the rectangles to draw (`MinimapItem`).
- `CanvasMinimap` `onRequestPan(pan)` — a click or drag on the minimap asks to pan.
- `CanvasMinimapHandle.update(pan, zoom, canvasWidth, canvasHeight)` — keep its viewport rectangle in step with the camera.

### Advanced integration

Only for board-wide followers and custom registries:

- `canvasGesture` — `isActive`, `subscribe(listener(active))`: pause expensive work such as virtualization mid-gesture. The canvas drives `set`.
- `canvasTransformActivity` — `subscribe(listener)`: wake transform followers (cursors, floating toolbars) on each applied frame instead of polling. The canvas drives `notify`.
- `createSelfSuspendingFrameLoop(step, schedule?, cancel?)` — a frame loop (`SelfSuspendingFrameLoop`) that runs while `step(now)` returns true: `wake()`, `stop()`, `isRunning`.
- `CanvasItemRegistryContext` — the registry `CanvasItem` registers with (`register`, `unregister`, optional `getSnapshot`, `subscribe`; entries `x`, `y`, `width`, `height`, optional `anonymous`), for custom containment.

## Pitfalls

- Adding the camera offset to item coordinates, or storing screen positions. The canvas applies pan and zoom.
- Putting fixed chrome inside a `CanvasItem`: it moves and scales with the board. Use `CanvasOverlay` or the host layout.
- Persisting on every `onMove` or `onResize` frame instead of on the matching end callback, or saving every note blur without comparing the text.
- Handling the same interaction through both a callback and its message: the work runs twice.
- Leaving keyboard users only pointer gestures or Pixi markers. Provide host controls that update the same data.
- Rendering a `CanvasItem` in a jsdom spec without a no-op `ResizeObserver` substitute: jsdom lacks it and the item measures itself with one. Gestures, layout and Pixi drawing still need a real browser.
