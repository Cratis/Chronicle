<!-- cratis-ai-managed: skills/cratis-components-build-canvas/references/typescript.md -->
# Build a Canvas board in React

## Contents

- Set up
- Default board
- Bring items into view
- Fixed chrome and anchored popups
- Avoid
- When it goes off the usual path
- Topic references

Names such as `Station`, `StationBoard` and `openStation` are illustrative; use the application's domain language.

## Set up

Install `pixi.js` within the peer range `@cratis/components` declares. Load the stylesheets once, in the application's CSS entry file (the package stylesheets ship no type declarations, so do not import them from TypeScript):

```css
@import '@cratis/components/tokens';
@import '@cratis/components/styles';
@import '@cratis/components/theme'; /* only for the baseline look */
```

With per-area stylesheets, import `@cratis/components/styles/base` instead of `styles`, and load `@cratis/components/Canvas/styles` from a CSS file imported by the module that mounts the board. Add `@cratis/components/FloatingToolbar/styles` there when the board uses `FloatingToolbar`; the Canvas stylesheet does not carry it and the toolbar cannot follow its item without it (the aggregate `styles` already includes it). Import every Canvas component, shape, chat-kit part and type from `@cratis/components/Canvas`. Message hooks (`useOnMessage`, `useMessenger`, `MessengerScope`) come from `@cratis/arc.react/messaging`, and `Guid` from `@cratis/fundamentals`.

## Default board

Put the board in the owning feature's slice. The host keeps the items in state with stable ids and world coordinates, and passes a handler that receives an id:

```tsx
import { Canvas, CanvasItem } from '@cratis/components/Canvas';
import './StationBoard.css';

export type Station = { id: string; name: string; x: number; y: number };

type StationBoardProps = { stations: Station[]; openStation: (id: string) => void };

export function StationBoard({ stations, openStation }: StationBoardProps) {
    return (
        <div className="station-board">
            <Canvas className="station-board__surface" showMinimap>
                {stations.map(station => (
                    <CanvasItem key={station.id} id={station.id} x={station.x} y={station.y}>
                        <button type="button" className="station-card" onClick={() => openStation(station.id)}>
                            {station.name}
                        </button>
                    </CanvasItem>
                ))}
            </Canvas>
        </div>
    );
}
```

In `StationBoard.css`: `.station-board { height: 480px; }`, `.station-board__surface { width: 100%; height: 100%; }` and `.station-card { width: 160px; height: 48px; }`.

Pass `controlsLabels={{ toggleMinimap, zoomOut, resetZoom, zoomIn, help }}` with translated strings in a localized application. Verify in a browser: pan and zoom move the cards while `stations` keeps its coordinates; Tab reaches each card, and activating one hands its id to `openStation`.

## Bring items into view

Keep the `CanvasHandle` from `onHandleReady` in a ref. Center an item by its world center, and offer the same navigation from a host list so keyboard users can reach it:

```tsx
const canvas = useRef<CanvasHandle | null>(null);

const showStation = (station: Station) =>
    canvas.current?.smoothPanToWorld(station.x + 80, station.y + 24);

const showAll = () => {
    const rect = canvas.current?.getContainerRect();
    const bounds = canvas.current?.getItemBounds() ?? [];
    if (!rect || bounds.length === 0) return;
    const left = Math.min(...bounds.map(b => b.x));
    const top = Math.min(...bounds.map(b => b.y));
    const right = Math.max(...bounds.map(b => b.x + b.width));
    const bottom = Math.max(...bounds.map(b => b.y + b.height));
    const zoom = 0.9 * Math.min(rect.width / (right - left), rect.height / (bottom - top));
    canvas.current?.smoothPanZoomToWorld((left + right) / 2, (top + bottom) / 2, zoom);
};

// <Canvas ... onHandleReady={handle => { canvas.current = handle; }}>
```

The requested zoom is clamped to `minZoom`/`maxZoom`. Starting a move cancels one still running. To mirror the camera (a zoom readout, a saved view), use `onTransformChange={(zoom, pan) => ...}` and keep that state apart from item edits: panning must not mark the board as changed. Restore a saved view through `initialZoom` and `initialPan`, which are read only at mount.

## Fixed chrome and anchored popups

Chrome that must stay put (an inspector, a legend) goes in the host layout or in `CanvasOverlay`, which portals to the document body; position it with host CSS such as `position: fixed`.

A menu or picker opened from an item uses `AnchoredOverlay` so it escapes the canvas clip:

```tsx
const anchor = useRef<HTMLButtonElement>(null);
const [menuOpen, setMenuOpen] = useState(false);

<CanvasItem id={station.id} x={station.x} y={station.y}>
    <button ref={anchor} type="button" aria-expanded={menuOpen} onClick={() => setMenuOpen(open => !open)}>
        {station.name}
    </button>
    <AnchoredOverlay anchorRef={anchor} open={menuOpen} side="right">
        <StationMenu stationId={station.id} onDone={() => setMenuOpen(false)} />
    </AnchoredOverlay>
</CanvasItem>
```

`AnchoredOverlay` repositions on window resize and scroll, not on pan or zoom, and never dismisses itself: close it from `onTransformChange`, `Escape` and outside clicks in the host.

Actions for one selected item (copy, colour, delete) use `FloatingToolbar` instead, imported from `@cratis/components/FloatingToolbar`. Render it as a direct child of the `CanvasItem`, only while the item is selected and the board is not `readOnly`, and pass `track={canvasTransformActivity.subscribe}` (from `@cratis/components/Canvas`) so it follows pan and zoom. The toolbar sits against the element it is rendered in, so a wrapper between it and the `CanvasItem` becomes the anchor; keep the toolbar a direct child by default. When it must be nested deeper, put a ref on a DOM element you render yourself that bounds the item's content and pass it as `anchor`; `CanvasItem` exposes no ref of its own. Its actions and placement are in the floating toolbar reference of `cratis-components-compose-toolbar` (`references/floating-toolbar.md`).

## Avoid

- Don't add the camera offset to `x` or `y`; the canvas applies it when it positions the item.
- Don't put fixed controls inside a `CanvasItem`; items move and scale with the board.
- Don't lift an item with a descendant's `z-index`; set `zIndex` on the `CanvasItem`.
- Don't render content positioned by screen coordinates inside `Canvas`; convert to world coordinates first.

## When it goes off the usual path

- **Blank board on mount:** check that the wrapper has a nonzero height and that `pixi.js` is installed before changing coordinates.
- **TypeScript rejects a Pixi object passed to the canvas:** two copies of `pixi.js` are resolved; dedupe to one.
- **The host owns empty-background drag** (rubber-band selection): pass `backgroundDragPans={false}`; wheel, middle-button and touch still pan.
- **The host supplies its own zoom controls:** pass `showControls={false}` and drive the camera through the handle. To keep the integrated bar clear of a host panel, set `--canvas-viewport-left` or `--canvas-viewport-right` on an ancestor.
- **View-only board:** pass `readOnly`; content no longer receives pointer or keyboard input. Close any `CanvasOverlay` or `AnchoredOverlay` content (inspectors, pickers, menus) and unmount any `FloatingToolbar` at the same time, because they are portaled outside the blocked layer and stay clickable even when selection survives the switch. `readOnly` only presents the board; the server still authorizes every command.
- **A jsdom spec renders a `CanvasItem`:** jsdom has no `ResizeObserver`; install a no-op substitute before rendering:

  ```tsx
  globalThis.ResizeObserver ??= class {
      observe() {}
      unobserve() {}
      disconnect() {}
  };
  ```

  Assert data and handler calls there; check gestures, layout and Pixi drawing in a browser.

## Topic references

- [Notes and regions](typescript-shapes.md): controlled `Note` and `Region`, persistence, membership messages and messages for your own shapes.
- [Conversations on the board](typescript-chat.md): `ChatBubble` markers, the `Chat` panel, reactions and mentions.
- [Pixi items](typescript-pixi-items.md): dense markers through `items` and `renderItem`, item identity, and custom drawing through `onReady`.
- [Props reference](typescript-props.md): every exported component's props and types, including standalone controls, minimap and the chat-kit parts.
