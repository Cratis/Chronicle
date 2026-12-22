<!-- cratis-ai-managed: skills/cratis-components-compose-toolbar/references/floating-toolbar.md -->
# FloatingToolbar: actions for one selected item

## Contents

- When to use it
- Default path
- Actions
- Placement
- Following the item
- Overflow menu
- Keyboard and events
- Pitfalls

## When to use it

| Need | Use |
|---|---|
| Actions that apply to one selected item, shown next to it (copy, pin, a colour choice, delete) | `FloatingToolbar` |
| A persistent palette of tools or modes for the whole surface | `Toolbar` |
| A row of labeled page commands | `ActionMenubar` (see `cratis-components-choose-control`) |

`FloatingToolbar` is React-only and is a separate component from the `Toolbar` family: it takes a list of action objects, not `ToolbarButton` children. It is most often used on a canvas item, but it works against any element.

## Default path

1. Load the Components stylesheets as for `Toolbar`. With per-area loading, add `@cratis/components/FloatingToolbar/styles` after `@cratis/components/styles/base`.
2. Render `FloatingToolbar` inside the item it belongs to, and mount it only while that item is selected and the surface is editable. On a `Canvas` with `readOnly`, unmount it: the toolbar is rendered outside the read-only surface, so its actions would still respond.
3. Give it a `label` (the toolbar's accessible name) and an `actions` array.
4. On a canvas, pass `track={canvasTransformActivity.subscribe}` so the toolbar follows pan and zoom.

```tsx
import { CanvasItem, canvasTransformActivity } from '@cratis/components/Canvas';
import { FloatingToolbar, type FloatingToolbarAction } from '@cratis/components/FloatingToolbar';

type NoteProps = { selected: boolean; readOnly: boolean; pinned: boolean; onCopy: () => void; onTogglePin: () => void; onDelete: () => void };

export const Note = ({ selected, readOnly, pinned, onCopy, onTogglePin, onDelete }: NoteProps) => {
    const actions: FloatingToolbarAction[] = [
        { id: 'copy', label: 'Copy', icon: <span aria-hidden='true'>⧉</span>, onClick: onCopy },
        { id: 'pin', label: 'Pin', icon: <span aria-hidden='true'>⚑</span>, active: pinned, onClick: onTogglePin },
        { id: 'delete', label: 'Delete', icon: <span aria-hidden='true'>✕</span>, danger: true, separated: true, onClick: onDelete },
    ];
    return (
        <CanvasItem x={100} y={80}>
            <div className='note'>Note</div>
            {selected && !readOnly && <FloatingToolbar label='Note actions' actions={actions} track={canvasTransformActivity.subscribe} />}
        </CanvasItem>
    );
};
```

The toolbar owns presentation, position and keyboard focus. The application owns selection, the read-only state it also passes to the canvas, the toggle state behind `active`, and what each `onClick` does. Item names and glyphs here are illustrative.

Exports from `@cratis/components/FloatingToolbar`: the `FloatingToolbar` component and the types `FloatingToolbarProps`, `FloatingToolbarAction`, `FloatingToolbarSide` and `FloatingToolbarAlign`.

## Actions

Each entry of `actions` renders one icon button with a tooltip, in array order.

| Field | Effect |
|---|---|
| `id` (required) | Identifies the action; unique within the toolbar. |
| `label` (required) | The button's accessible name and its tooltip. |
| `icon` | The glyph: a React node or an icon-font class string. |
| `swatch` | A colour chip shown instead of the icon. Any CSS colour value, such as `#facc15` or `var(--my-color)`. |
| `onClick` | Activation callback, typed as `() => void`, run when the button is pressed. Do not depend on an argument. |
| `active` | Makes the action a toggle that announces as pressed or not pressed. Pass `true` or `false` on a toggle; leave it undefined on a plain action. |
| `danger` | Styles the action as destructive. |
| `separated` | Draws a divider before the action. Ignored on the first action. |
| `disabled` | Blocks `onClick` and keeps the button out of arrow-key navigation. |

Give every action either an `icon` or a `swatch`. With both, the swatch is shown.

## Placement

| Prop | Values | Effect |
|---|---|---|
| `side` | `'above'` (default), `'below'` | The side of the item the toolbar sits on. It flips to the other side only when the preferred side lacks room and the other side has it. When neither side fits it keeps the preferred side and is shifted towards the viewport. A toolbar larger than the viewport still overflows it. |
| `align` | `'center'` (default), `'start'`, `'end'` | The edge of the item it lines up with. These are physical edges and do not flip in right-to-left layouts. |
| `anchor` | a ref to an element | Edge case: positions against that element instead of the item the toolbar is rendered in. |

- By default the toolbar positions against its parent element, the element it is rendered directly inside. It never positions against the viewport.
- It is rendered through a portal into the application's overlay container, not inside the item, so the item does not need `position: relative`.
- A scrolling or `overflow: hidden` ancestor of the item does not clip it, and canvas zoom does not scale it, as long as the overlay container lies outside those elements. By default that container is the document body.
- It is hidden while its anchor (the parent element, or the `anchor` element when given) lies wholly outside the visible area. This area is the intersection of the viewport and the boxes of all scrolling or clipping ancestors below the document body.
- It stacks just below the dialog layer; inside a dialog it stacks above that dialog.
- `className` adds a class to the toolbar element.

## Following the item

The toolbar re-positions on its own when a render that includes the toolbar moves the item, when the item or the toolbar changes size, when anything scrolls and when the window resizes.

Any other move needs `track`: a host render that does not re-render the toolbar, or a move made outside React. A canvas pans and zooms by updating the DOM directly, which does not re-render its items, so on a canvas pass `track={canvasTransformActivity.subscribe}`.

Edge case, for another host that moves items without re-rendering: `track` is a function that receives an `update` callback, calls it on every movement and returns the function that unsubscribes.

## Overflow menu

Pass `children` to add content after the actions. Put less common actions in a `Menu` (from `@cratis/components/Menu`) given as the child. With per-area style loading, also add `@cratis/components/Menu/styles`.

An open menu panel does not follow canvas pan or zoom, even when the toolbar has `track`. On a canvas, control the menu and close it when the camera moves:

```tsx
const [menuOpen, setMenuOpen] = useState(false);
useEffect(() => canvasTransformActivity.subscribe(() => setMenuOpen(false)), []);

<FloatingToolbar label='Note actions' actions={actions} track={canvasTransformActivity.subscribe}>
    <Menu
        label='More actions'
        open={menuOpen}
        onOpenChange={setMenuOpen}
        trigger={props => <button type='button' {...props}>More</button>}
    >
        {() => (
            <>
                <MenuItem onSelect={onArchive}>Archive</MenuItem>
                <MenuItem onSelect={onMove}>Move</MenuItem>
            </>
        )}
    </Menu>
</FloatingToolbar>
```

Off a canvas, omit `track`, `open` and `onOpenChange`; the menu then manages its own open state.

The menu's trigger takes part in the toolbar's arrow-key navigation, after the actions. A pointer press on another action closes an open menu; moving to an action with the keyboard is not such a press.

## Keyboard and events

- The toolbar has the toolbar role, named by `label`. A toggle exposes its pressed state.
- The actions share one Tab stop. Left and Right arrow keys (swapped in right-to-left layouts), Home and End move between the enabled buttons, including focusable `children`. Up and Down do nothing.
- A focusable element passed as `children`, such as the plain `button` trigger in the menu example, keeps its own Tab stop, so that toolbar has two.
- Tab order follows the item: Tab reaches the toolbar at the item's place in the page, although the toolbar is rendered elsewhere in the DOM. Leaving is best-effort. Shift+Tab from the first Tab stop (any focused action) goes to the previous focusable control from the item's place. Tab from the last Tab stop (an action or a tabbable `children` element) goes to the next one. If the toolbar cannot move focus, the browser's own Tab order applies, counted from where the toolbar is rendered. Do not rely on a particular control receiving focus after the toolbar.
- `pointerdown`, `mousedown`, `click` and `dblclick` on the toolbar do not bubble to the item or the canvas, so pressing an action does not start a pan, a drag, a deselect or a marquee. Other pointer and mouse events, such as `pointerup` and `pointermove`, still bubble.
- Enter and Space pressed in the toolbar do not reach the host, with or without modifier keys. Left, Right, Home, End and Tab are kept from the host only when they move focus; one that has nowhere to go still bubbles.
- A key press that a control inside the toolbar has already handled and default-prevented does not reach the host either.
- Escape and other shortcuts pressed on a toolbar button reach the host, so the host can still deselect on Escape. Escape pressed inside an open `Menu` panel closes the menu and does not reach the host.

## Pitfalls

- Do not keep the toolbar mounted for unselected items or on a read-only canvas. It has no `visible` prop; mounting is what shows it, and a mounted toolbar stays clickable on a read-only canvas.
- Do not wrap it in an element of its own or position it yourself. Its parent element is the anchor, so a wrapper becomes the anchor. Render it directly inside the item, or pass `anchor`.
- On a canvas, omitting `track` leaves the toolbar behind while the user pans or zooms. A `Menu` inside it needs closing on camera movement as well; see Overflow menu.
- An off toggle needs `active: false`. With `active` undefined the button is a plain action and announces no pressed state.
- Do not use it as the surface's tool palette. Tools and modes that stay on screen belong in `Toolbar`.
- Do not rely on a click handler on the item or canvas to observe toolbar presses; press and click events are stopped at the toolbar. Act in the action's `onClick`.
