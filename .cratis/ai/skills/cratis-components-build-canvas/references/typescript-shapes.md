<!-- cratis-ai-managed: skills/cratis-components-build-canvas/references/typescript-shapes.md -->
# Notes and regions in React

## Contents

- Notes
- Regions
- Membership messages
- Containment from your own data
- Messages for your own shapes

`Note` and `Region` are controlled: they render the data you pass and report gestures; your state moves them. Names such as `saveNote`, `Zone` and `assignToZone` are illustrative.

## Notes

Update state on every `onMove` and `onResize`, and save once on the matching end callback. `onTextChange` fires on every blur, so compare before saving. Raise an expanded note with `zIndex`, because a note cannot lift itself above another item. Every note reports its expanded state on mount and again whenever its `onExpandedChange` callback changes identity, so pass one stable callback, and on collapse clear only when the reporting note is the expanded one.

```tsx
import { useCallback, useState } from 'react';
import { Canvas, CanvasItem, Note, type NoteData } from '@cratis/components/Canvas';

type NotesBoardProps = { initialNotes: NoteData[]; saveNote: (note: NoteData) => void };

export function NotesBoard({ initialNotes, saveNote }: NotesBoardProps) {
    const [notes, setNotes] = useState(initialNotes);
    const [selected, setSelected] = useState<string[]>([]);
    const [expanded, setExpanded] = useState<string>();

    const update = (id: string, changes: Partial<NoteData>) =>
        setNotes(current => current.map(note => (note.id === id ? { ...note, ...changes } : note)));
    const save = (id: string) => {
        const note = notes.find(candidate => candidate.id === id);
        if (note) saveNote(note);
    };
    const expandedChanged = useCallback((id: string, isExpanded: boolean) =>
        setExpanded(current => (isExpanded ? id : current === id ? undefined : current)), []);
    const select = (id: string, additive: boolean) =>
        setSelected(current => (additive ? (current.includes(id) ? current.filter(other => other !== id) : [...current, id]) : [id]));
    const changeText = (id: string, text: string) => {
        const note = notes.find(candidate => candidate.id === id);
        if (!note || note.text === text) return;
        update(id, { text });
        saveNote({ ...note, text });
    };

    return (
        <Canvas className="notes-board__surface">
            {notes.map(note => (
                <CanvasItem key={note.id} id={note.id} x={note.x} y={note.y} zIndex={expanded === note.id ? 1 : undefined}>
                    <Note
                        note={note}
                        selected={selected.includes(note.id)}
                        onSelect={select}
                        onMove={(id, x, y) => update(id, { x, y })}
                        onMoveEnd={save}
                        onResize={(id, x, y, width, height) => update(id, { x, y, width, height })}
                        onResizeEnd={save}
                        onTextChange={changeText}
                        onExpandedChange={expandedChanged} />
                </CanvasItem>
            ))}
        </Canvas>
    );
}
```

`onResize` reports `x` and `y` too, because dragging a top or left handle moves the origin. `Escape` leaves the editor without calling `onTextChange`.

## Regions

A press on the title bar selects the region (additive with Shift, Meta or Ctrl) and starts a move; a press on its body reaches the host. Wrap it in a `CanvasItem` carrying the region's own id, so it does not report itself as a member. Render regions before the items they hold, so the items paint above them.

```tsx
{zones.map(zone => (
    <CanvasItem key={zone.id} id={zone.id} x={zone.x} y={zone.y}>
        <Region
            region={zone}
            selected={selectedZone === zone.id}
            onSelect={id => setSelectedZone(id)}
            onMove={(id, x, y) => updateZone(id, { x, y })}
            onMoveEnd={saveZone}
            onResize={(id, x, y, width, height) => updateZone(id, { x, y, width, height })}
            onResizeEnd={saveZone}
            onNameChange={(id, name) => renameZone(id, name)} />
    </CanvasItem>
))}
{stations.map(station => (
    <CanvasItem key={station.id} id={station.id} x={station.x} y={station.y}>
        <StationCard station={station} />
    </CanvasItem>
))}
```

`zones` holds `RegionData` (`id`, `x`, `y`, `width`, `height`, `name`). `onNameChange` already receives a trimmed, non-blank, changed name, so save it directly. `children` of a `Region` render relative to its top-left inside the wrapping `CanvasItem`, so they follow the region when it moves; they are decoration only and never members. Membership comes from the board's registry of identified `CanvasItem`s at their own world `x`/`y`, not from DOM nesting. Never give a `CanvasItem` inside a region's `children` an `id`: it would register region-local coordinates and be misjudged. Render members as world-positioned siblings, as `stations` above.

## Membership messages

A region publishes `ItemAddedToRegion` and `ItemRemovedFromRegion` (`regionId`, `itemId`) on the messenger its board resolves. Put the board and the listener under one `MessengerScope` so they share a messenger, or rely on the Arc root messenger:

```tsx
import { MessengerScope, useOnMessage } from '@cratis/arc.react/messaging';
import { ItemAddedToRegion, ItemRemovedFromRegion } from '@cratis/components/Canvas';

type ZoneMembershipProps = {
    assignToZone: (zoneId: string, stationId: string) => void;
    removeFromZone: (zoneId: string, stationId: string) => void;
};

function ZoneMembership({ assignToZone, removeFromZone }: ZoneMembershipProps) {
    useOnMessage(ItemAddedToRegion, message => assignToZone(message.regionId, message.itemId));
    useOnMessage(ItemRemovedFromRegion, message => removeFromZone(message.regionId, message.itemId));
    return null;
}

<MessengerScope>
    <ZoneBoard />
    <ZoneMembership assignToZone={assignToZone} removeFromZone={removeFromZone} />
</MessengerScope>
```

Know what the messages mean before persisting from them:

- When a region mounts, it reports every item already inside it as added, so handle adds idempotently.
- An item that stops rendering (deleted, filtered out) is reported as removed; a region that unmounts reports nothing.
- Only items whose `CanvasItem` has an `id` are reported, by center point; overlapping regions may both claim an item.
- `NoteTextChanged` (`noteId`, `text`) follows `onTextChange` the same way. Handle an interaction through its callback or its message, not both.

## Containment from your own data

When membership is saved as part of a move, compute it at the end callback from host state with `itemsWithinRegion`, the same center-point test the messages use:

```tsx
import { itemsWithinRegion, type RegionContainmentBounds, type RegionData } from '@cratis/components/Canvas';

const stationsIn = (zone: RegionData) =>
    itemsWithinRegion(zone, stations.map(station => [station.id, { x: station.x, y: station.y, width: 160, height: 48 }] as [string, RegionContainmentBounds]));
```

Pass the region's id as the third argument when the candidate list includes the region itself.

## Messages for your own shapes

A custom shape keeps its callback as the contract and may also publish a message at the commit point of the interaction, never on intermediate frames:

```tsx
import { useMessenger } from '@cratis/arc.react/messaging';

export class StationFlagged {
    constructor(readonly stationId: string, readonly flagged: boolean) {}
}

// Inside the shape:
const messenger = useMessenger();
const toggleFlag = () => {
    onFlag(station.id, !station.flagged);
    messenger.publish(new StationFlagged(station.id, !station.flagged));
};
```

`useMessenger()` resolves the nearest `MessengerScope`, else the Arc root messenger. If the application configures an Arc context without a messenger, guard the call (`messenger?.publish(...)`) as the built-in shapes do.
