<!-- cratis-ai-managed: skills/cratis-components-explore-data/references/typescript-timemachine.md -->
# TimeMachine in TypeScript

Import from `@cratis/components/TimeMachine`. Exports: `TimeMachine`, `ReadModelView`, `EventsView`, `Properties`, `defaultTimeMachineLabels`, and the types `TimeMachineProps`, `EventsViewProps`, `EventsViewParts`, `TimeMachineLabels`, `Version`, `Event`, `TimelineEntry`. Names in examples are illustrative.

## Types

- `Version`: `{ id: string; timestamp: Date; label: string; content: ReactNode; events?: Event[] }`.
- `Event`: `{ sequenceNumber: number; type: string; occurred: Date; content: Record<string, unknown> }`. Convert serialized dates with `new Date(...)` before rendering.
- `TimelineEntry`: `{ id: string; timestamp: Date; label: string }`, one timeline stop; no exported component takes it.
- `TimeMachineLabels`: eleven required strings: `readModelView`, `eventsView`, `previousVersion`, `nextVersion`, `showRelatedEvents`, `showReadModelSnapshot`, `scrollToTop`, `scrollToBottom`, `eventTimelineRegion`, `readModelSnapshotRegion`, `relatedEventsRegion`. `defaultTimeMachineLabels` holds the English set.

## TimeMachine

- `versions` (required), `currentVersionIndex` (initial only), `onVersionChange(index)`, `scrollSensitivity` (wheel delta per step), `labels: Partial<TimeMachineLabels>` merged over the defaults.
- No `className`: the root is `.time-machine` at full viewport height. Size it from a host wrapper (`.station-history .time-machine { height: 32rem; }`).
- To open on another version later, remount with a new `key`; prop changes after mount do not move the selection.

## ReadModelView

Controlled stacked cards: `versions`, `selectedIndex`, `hoveredIndex: number | null`, `onVersionSelect(index)`, `onHoveringCardChange(isHovering)`, optional complete `labels`. Needs the standalone wrapper.

## EventsView

`events: Event[]`, `className`, `labels` (complete; spread `defaultTimeMachineLabels` to change a few), `pt: EventsViewParts` with HTML attributes for `timeline`, `event`, `separator`, `marker`, `connector`, `content`. Do not pass `ptOptions` or `unstyled`; both are deprecated and have no effect. Needs the standalone wrapper.

## Standalone wrapper

Both standalone parts fill their nearest positioned ancestor (the event timeline is absolutely positioned; the cards and starfield fill it), and their colors come from `--tm-*` custom properties declared only on the `.time-machine` root. Give them a wrapper carrying that root class plus a host class with a bounded height; the class supplies the theme, `position: relative` and hidden overflow:

```tsx
<div className="time-machine station-events">
    <EventsView events={events} />
</div>
```

```css
.time-machine.station-events { height: 25rem; }
```

Override any of the theme properties on the wrapper or the TimeMachine root to restyle: `--tm-bg-deep`, `--tm-bg-deepest`, `--tm-text`, `--tm-text-muted`, `--tm-text-dim`, `--tm-text-faint`, `--tm-surface`, `--tm-surface-hover`, `--tm-surface-active`, `--tm-border`, `--tm-border-subtle`, `--tm-accent`, `--tm-accent-bg`, `--tm-accent-bg-hover`, `--tm-accent-border`, `--tm-accent-border-hover`, `--tm-accent-glow`, `--tm-dark-surface`.

## Properties

`<Properties data={record} align="right" className="…" />` renders a key/value table. `data` is `Record<string, unknown>`; nested objects show as `{...}` and arrays as `Array[n]`, so flatten what readers must see.
