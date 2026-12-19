<!-- cratis-ai-managed: skills/cratis-components-build-canvas/references/typescript-pixi-items.md -->
# Pixi items in React

Use Pixi items for dense, non-interactive markers. Each item extends `CanvasItemData` (stable `id`, world `x`, `y`). `renderItem(item)` returns a `PIXI.Container` (a `Graphics` is one), never a React node; `onItemPointerDown(item, event)` activates a marker. Names are illustrative.

```tsx
import { Graphics } from 'pixi.js';
import { Canvas } from '@cratis/components/Canvas';

<Canvas className="station-board__surface" items={stations}
    renderItem={() => new Graphics().circle(0, 0, 6).fill(0x2563eb)}
    onItemPointerDown={station => openStation(station.id)} />
```

- `renderItem` runs once per id. Moving an item (new `x`/`y`) only repositions it; to change its look, give it a new id or change the container through `onReady`.
- Markers are not keyboard-focusable and have no accessible name: keep a DOM path (a list, a `CanvasItem`) for anything a marker opens.
- Import Pixi from the same single `pixi.js` copy the canvas resolves.
- Check in a browser: zoom in, click a marker at its new screen position, and confirm `onItemPointerDown` receives that item's id.

## Custom drawing

`onReady={({ app, world }) => ...}` hands over the Pixi application and the camera-following `world` container after initialization. Add your own display objects to `world` (world coordinates) and remove them when the board unmounts.

The canvas has no running ticker: it renders only after item changes and camera frames. After every add, change or removal of your own objects, including removing the last one, render explicitly, or the change stays invisible until the next pan or zoom:

```tsx
import { useRef } from 'react';
import type { Graphics } from 'pixi.js';
import { Canvas, type CanvasContext } from '@cratis/components/Canvas';

const pixi = useRef<CanvasContext | undefined>(undefined);

const showRoute = (path: Graphics) => {
    if (!pixi.current) return;
    const { app, world } = pixi.current;
    world.addChild(path);
    app.renderer.render(app.stage);
};

<Canvas className="station-board__surface" onReady={context => { pixi.current = context; }} />
```

Removing works the same way: `world.removeChild(path)`, `path.destroy()`, then `app.renderer.render(app.stage)`.

## Item identity on DOM items

A `CanvasItem` without `id` registers under a generated key: it still counts for the minimap and `getItemBounds`, but never for region membership. The canvas `id`, the React `key` and the id a click handler sends are separate; set each deliberately.
