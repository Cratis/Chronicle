<!-- cratis-ai-managed: skills/cratis-components-explore-data/references/typescript.md -->
# Explore data in TypeScript

## Contents

- Setup
- PivotViewer
- FilterPanel
- TimeMachine
- Topic references

Cratis Components is a React library; everything below is TypeScript/TSX. Station names are illustrative.

## Setup

- Import each surface from its subpath: `@cratis/components/PivotViewer`, `@cratis/components/Filter`, `@cratis/components/TimeMachine`.
- Load styles once at the application root, always starting with `@cratis/components/tokens`. Then either `@cratis/components/styles` (everything), or `@cratis/components/styles/base` plus one entry per mounted surface (`@cratis/components/PivotViewer/styles`, `@cratis/components/Filter/styles`, `@cratis/components/TimeMachine/styles`).
- Install `pixi.js` at the peer range `@cratis/components` declares before importing PivotViewer, and confirm the lockfile holds one Pixi version (`npm ls pixi.js`, `yarn why pixi.js` or `pnpm why pixi.js`); deduplicate when two appear.
- Render inside the application's `CratisComponentsProvider` (`cratis-components-theme-application`). `value={{ messages: { filter: { label, searchAriaLabel } } }}` names every filter panel and panel search at once.

## PivotViewer

Keep definitions at module level (or memoized) so the column store is not rebuilt on every render. Detail content that needs hooks lives in its own component, keyed by item:

```tsx
import { PivotViewer } from '@cratis/components/PivotViewer';
import type { PivotDimension, PivotFilter } from '@cratis/components/PivotViewer';

type Station = { id: string; name: string; region: string; status: string; commissioned: string; elevation: number; tags: string[] };

const dimensions: PivotDimension<Station>[] = [
    { key: 'region', label: 'Region', getValue: station => station.region },
    { key: 'commissioned', label: 'Commissioned', getValue: station => station.commissioned.slice(0, 7) },
];
const filters: PivotFilter<Station>[] = [
    { key: 'status', label: 'Status', getValue: station => station.status, multi: true },
    { key: 'elevation', label: 'Elevation', getValue: station => station.elevation, type: 'number' },
];
const searchFields = [(station: Station) => station.name, (station: Station) => station.tags];
const labels = { itemCount: (count: number) => `${count} stations` };

function StationDetails({ station, onRetire }: { station: Station; onRetire: (id: string) => void }) {
    return <button type="button" onClick={() => onRetire(station.id)}>Retire {station.name}</button>;
}

export function StationExplorer({ stations, isLoading, onRetire }: {
    stations: Station[]; isLoading: boolean; onRetire: (id: string) => void;
}) {
    return <div style={{ height: 600, display: 'flex', flexDirection: 'column' }}>
        <PivotViewer data={stations}
            dimensions={dimensions} filters={filters} searchFields={searchFields} labels={labels}
            isLoading={isLoading} emptyContent={<p>No stations match.</p>}
            cardRenderer={station => ({ title: station.name, labels: ['Status'], values: [station.status] })}
            detailRenderer={selected => {
                const station = stations.find(candidate => candidate.id === selected.id) ?? selected;
                return <StationDetails key={station.id} station={station} onRetire={onRetire} />;
            }} />
    </div>;
}
```

- `onRetire` stands for the host's command call; after it succeeds, refresh `stations` from the query. The drawer holds the clicked object, so `detailRenderer` looks the current one up by `id` to show fresh values.
- Stations carry a text `id`, so no `getItemId` is needed. For items keyed otherwise, pass a domain key read from the item, such as `getItemId={sensor => sensor.serialNumber}`; never use the index argument.
- `commissioned.slice(0, 7)` turns an ISO date into a readable, sortable month column (`2024-03`) whose label click narrows to that month. A numeric or date dimension would label its columns with raw lower bounds (dates as milliseconds), and clicking those labels narrows nothing.
- The drawer heading reads `name`, else `type`, else "Event".
- `searchFields` entries must be plain property access; `getPropertyPath(accessor)` shows the path the viewer will read (empty means it matches nothing).

Details: [typescript-pivotviewer.md](typescript-pivotviewer.md).

## FilterPanel

The panel is controlled. Map hook results to panel props by name:

| Panel prop | `useFilterState` result |
|---|---|
| `filterValues`, `rangeValues`, `customValues`, `expandedFilterKey` | same names |
| `onFilterToggle` | `handleToggleFilter` |
| `onFilterClear` | `handleClearFilter` |
| `onRangeChange` | `handleRangeChange` |
| `onCustomValueChange` | `handleCustomValueChange` |
| `onExpandedFilterChange` | `setExpandedFilterKey` |

`isOpen`, `onClose`, `anchorRef` (a `RefObject<HTMLButtonElement | null>` on the trigger) and `search`/`onSearchChange` stay in host state. Selections arrive as `FilterValues` (`Record<string, Set<string>>` of option keys), `RangeValues` (`Record<string, [number, number] | null>`) and `CustomFilterValues` (`Record<string, unknown>`).

Applying them to loaded data:

```tsx
const statuses = filterValues.status ?? new Set<string>();
const elevation = rangeValues.elevation ?? null;
const visible = stations.filter(station =>
    (statuses.size === 0 || statuses.has(station.status)) &&
    (!elevation || (station.elevation >= elevation[0] && station.elevation <= elevation[1])));
```

For a date range, give `numericRange` millisecond bounds (`date.getTime()`) and convert the selected pair back with `new Date(ms)`. For selectable dates (months, named periods), use default-type options with text keys instead.

Complete wiring with a custom editor: [typescript-composition.md](typescript-composition.md). Every prop and part: [typescript-filter.md](typescript-filter.md).

## TimeMachine

```tsx
import { Properties, TimeMachine } from '@cratis/components/TimeMachine';
import type { Version } from '@cratis/components/TimeMachine';

type StationSnapshot = { id: string; occurred: string; status: string; region: string };

export function StationHistory({ snapshots }: { snapshots: StationSnapshot[] }) {
    if (!snapshots.length) return <p>No station history.</p>;
    const versions: Version[] = snapshots.map(snapshot => ({
        id: snapshot.id,
        timestamp: new Date(snapshot.occurred),
        label: snapshot.status,
        content: <Properties data={{ status: snapshot.status, region: snapshot.region }} />,
    }));
    return <div className="station-history">
        <TimeMachine versions={versions} currentVersionIndex={versions.length - 1} />
    </div>;
}
```

```css
.station-history .time-machine { height: 32rem; }
```

- Memoize `versions` when the parent re-renders often; convert every timestamp and event `occurred` to `Date`.
- Attach `events: [{ sequenceNumber, type, occurred, content }]` to a version to show its events.
- Standalone `EventsView` or `ReadModelView`: see the standalone wrapper in [typescript-timemachine.md](typescript-timemachine.md).

## Topic references

- [typescript-pivotviewer.md](typescript-pivotviewer.md): PivotViewer types, identity, labels and colors.
- [typescript-filter.md](typescript-filter.md): FilterPanel, FilterEditor, CheckboxListFilter, RangeHistogramFilter, `useFilterState`, `buildHistogram`.
- [typescript-timemachine.md](typescript-timemachine.md): TimeMachine, ReadModelView, EventsView, Properties, label sets and the standalone wrapper.
- [typescript-composition.md](typescript-composition.md): complete FilterPanel wiring with a custom editor, and EventsView on its own.
