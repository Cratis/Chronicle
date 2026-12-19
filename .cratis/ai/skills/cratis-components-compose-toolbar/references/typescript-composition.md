<!-- cratis-ai-managed: skills/cratis-components-compose-toolbar/references/typescript-composition.md -->
# Toolbar composition in TypeScript (React)

## Contents

- Folder
- Fan-out
- Drawer catalogue
- Drag and drop
- Slots
- Layout regions
- Custom slot host

Names (shapes, `editor-tools`, `insertShape`) are illustrative. Toolbar components come from `@cratis/components/Toolbar`; `Fragment` and `useMemo` come from `react`.

## Folder

A compact folder shows its child tools in a grid beside the trigger. Child buttons keep their own `active`, `onClick` and `tooltipPosition`.

```tsx
<ToolbarFolder icon={<span aria-hidden='true'>▦</span>} title='Shapes'>
    <ToolbarButton icon={<span aria-hidden='true'>▭</span>} title='Rectangle' active={tool === 'rectangle'} onClick={() => setTool('rectangle')} />
    <ToolbarButton icon={<span aria-hidden='true'>◯</span>} title='Ellipse' active={tool === 'ellipse'} onClick={() => setTool('ellipse')} />
    <ToolbarButton icon={<span aria-hidden='true'>△</span>} title='Triangle' active={tool === 'triangle'} onClick={() => setTool('triangle')} />
</ToolbarFolder>
```

- Labeled rows instead of a grid: `mode='list'`.
- Narrower grid: `maxColumns={2}`.
- Palette on the right edge: `folderDirection='left'`.

## Fan-out

A fan-out opens a strip of tools in one of four directions; use `'down'` or `'up'` on a horizontal palette.

```tsx
<ToolbarFanOutItem icon={<span aria-hidden='true'>→</span>} tooltip='Connectors' fanOutDirection='down' tooltipPosition='bottom'>
    <ToolbarButton icon={<span aria-hidden='true'>→</span>} title='Straight connector' tooltipPosition='bottom' onClick={() => setTool('straight')} />
    <ToolbarButton icon={<span aria-hidden='true'>↪</span>} title='Curved connector' tooltipPosition='bottom' onClick={() => setTool('curved')} />
</ToolbarFanOutItem>
```

## Drawer catalogue

A drawer renders data items as labeled tiles under a heading, with a close button. Your app performs the insertion in `onActivate`.

```tsx
import type { ToolbarDrawerItem } from '@cratis/components/Toolbar';

type ShapePayload = { shape: string };

const shapes: ToolbarDrawerItem[] = [
    { id: 'rectangle', title: 'Rectangle', icon: <span aria-hidden='true'>▭</span>, payload: { shape: 'rectangle' } },
    { id: 'ellipse', title: 'Ellipse', icon: <span aria-hidden='true'>◯</span>, payload: { shape: 'ellipse' } },
    {
        id: 'image',
        title: 'Image',
        icon: <span aria-hidden='true'>▣</span>,
        payload: { shape: 'image' },
        disabled: true,
        disabledReason: 'Connect image storage first',
    },
];

<ToolbarFolder
    icon={<span aria-hidden='true'>＋</span>}
    title='Insert shape'
    presentation='drawer'
    heading='Shapes'
    items={shapes}
    onActivate={item => insertShape(item.payload as ShapePayload)}
    closeOnInsert
/>
```

The disabled Image tile neither activates nor drags, and exposes its reason as a tooltip and description. Arrow keys skip it, so keep the toolbar's default `Arrows` focus mode, where Tab still reaches it. Tiles are draggable by default; `draggable={false}` turns that off. `onItemDragStart(item, event)` and `onItemDragEnd(item, event)` observe tile drags; the drop itself is handled by the surface below.

## Drag and drop

Make buttons draggable on the toolbar (or per button), attach a JSON-serializable `data`, and keep a click path to the same operation.

```tsx
<Toolbar aria-label='Insert tools' draggable>
    <ToolbarButton
        icon={<span aria-hidden='true'>▭</span>}
        title='Rectangle'
        data={{ shape: 'rectangle' }}
        onClick={() => insertShape({ shape: 'rectangle' })}
    />
</Toolbar>
```

The surface allows the drop in `onDragOver`, then parses and validates the JSON in `onDrop`:

```tsx
const isShapePayload = (value: unknown): value is ShapePayload =>
    typeof value === 'object' && value !== null && typeof (value as ShapePayload).shape === 'string';

export const Board = ({ insertShape }: { insertShape: (payload: ShapePayload, at: { x: number; y: number }) => void }) => (
    <div
        className='board'
        onDragOver={event => event.preventDefault()}
        onDrop={event => {
            event.preventDefault();
            const raw = event.dataTransfer.getData('application/json');
            if (!raw) return;
            let payload: unknown;
            try { payload = JSON.parse(raw); } catch { return; }
            if (!isShapePayload(payload)) return;
            const bounds = event.currentTarget.getBoundingClientRect();
            insertShape(payload, { x: event.clientX - bounds.left, y: event.clientY - bounds.top });
        }}
    />
);
```

To observe drag starts, use the button's `onDragStart(data, event)` or the toolbar's `onItemDragStart(data, event)`; the toolbar's also receives drawer tile payloads.

## Slots

Put one `ToolbarSlotProvider` above both the toolbar and every contributing feature. A group host renders its own tools first, then contributions by ascending `order`. Hosts render the contributions as a list, so each contributor keys its root element with a key that is stable and unique within the slot, such as the feature's name. The key keeps a tool's component state and focus with that tool when another contributor leaves or changes its `order`.

```tsx
export const Editor = ({ gridEnabled }: { gridEnabled: boolean }) => (
    <ToolbarSlotProvider>
        <Toolbar aria-label='Editor tools'>
            <ToolbarGroup slotName='editor-tools'>
                <ToolbarButton icon={<span aria-hidden='true'>↖</span>} title='Select' onClick={selectTool} />
            </ToolbarGroup>
        </Toolbar>
        {gridEnabled && <GridFeature />}
        <MeasureFeature />
    </ToolbarSlotProvider>
);

const GridFeature = () => {
    const tools = useMemo(
        () => <ToolbarFolder key='grid' icon={<span aria-hidden='true'>#</span>} title='Grid'>{/* grid tools */}</ToolbarFolder>,
        [],
    );
    return <ToolbarSlot slotName='editor-tools' order={5}>{tools}</ToolbarSlot>;
};

const MeasureFeature = () => {
    const tools = useMemo(
        () => <ToolbarFolder key='measure' icon={<span aria-hidden='true'>⟷</span>} title='Measure'>{/* measure tools */}</ToolbarFolder>,
        [],
    );
    return <ToolbarSlot slotName='editor-tools' order={10}>{tools}</ToolbarSlot>;
};
```

When `gridEnabled` turns false, the Grid folder leaves and the Measure folder moves up one position. Because both contributions carry their own keys, Measure keeps its open state and focus. Without keys, the list falls back to positions: Measure would take over the Grid folder's component, opening if Grid was open, while its own trigger is removed and loses focus. The same applies when a contributor changes its `order`. A contribution with several root elements wraps them in a keyed `Fragment`.

A context becomes a host the same way, and its contributions are reachable only while it is active: `<ToolbarContext name='draw' slotName='draw-tools'>`.

## Layout regions

A `ToolbarLayout` renders every contribution to its `name` in place of its fallback children. Use it when a feature supplies whole groups and separators.

```tsx
<Toolbar aria-label='Editor tools'>
    <ToolbarButton icon={<span aria-hidden='true'>↖</span>} title='Select' onClick={selectTool} />
    <ToolbarLayout name='feature-tools'>
        <ToolbarGroup>
            <ToolbarButton icon={<span aria-hidden='true'>✎</span>} title='Draw' onClick={drawTool} />
        </ToolbarGroup>
    </ToolbarLayout>
</Toolbar>
```

A feature (under the same provider) replaces the fallback while it is mounted:

```tsx
const contribution = useMemo(
    () => (
        <Fragment key='snap-tools'>
            <ToolbarGroup>
                <ToolbarButton icon={<span aria-hidden='true'>⌖</span>} title='Snap to grid' onClick={toggleSnap} />
            </ToolbarGroup>
            <ToolbarSeparator />
            <ToolbarGroup>
                <ToolbarButton icon={<span aria-hidden='true'>⇲</span>} title='Resize' onClick={resizeTool} />
            </ToolbarGroup>
        </Fragment>
    ),
    [toggleSnap, resizeTool],
);

return <ToolbarSlot slotName='feature-tools'>{contribution}</ToolbarSlot>;
```

## Custom slot host

`useToolbarSlot(slotName)` returns the ordered contributions for your own container; it is empty without a provider or registrations. Render the array as it is, so the keys the contributors gave their elements stay in effect. Wrapping each entry in an element keyed by its index would move state and focus between tools whenever a contributor leaves or reorders.

```tsx
const PanelActions = () => {
    const contributions = useToolbarSlot('panel-actions');
    if (contributions.length === 0) return null;
    return <div className='panel-actions'>{contributions}</div>;
};
```
