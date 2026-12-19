<!-- cratis-ai-managed: skills/cratis-components-explore-data/references/typescript-composition.md -->
# Composition examples in TypeScript

## Contents

- FilterPanel with a custom editor
- EventsView on its own

Station names are illustrative.

## FilterPanel with a custom editor

```tsx
import { useRef, useState } from 'react';
import { FilterEditor, FilterPanel, useFilterState } from '@cratis/components/Filter';
import type { FilterDefinition } from '@cratis/components/Filter';

const filters: FilterDefinition[] = [
    { key: 'status', label: 'Status', multi: true, options: [
        { key: 'online', label: 'Online', value: 'online' },
        { key: 'offline', label: 'Offline', value: 'offline' },
    ] },
    { key: 'minimumBattery', label: 'Minimum battery', type: 'custom' },
];

export function FilteredStations() {
    const triggerRef = useRef<HTMLButtonElement>(null);
    const [isOpen, setIsOpen] = useState(false);
    const [search, setSearch] = useState('');
    const state = useFilterState(filters);
    const minimumBattery = typeof state.customValues.minimumBattery === 'number'
        ? state.customValues.minimumBattery : undefined;
    const statuses = [...(state.filterValues.status ?? [])];

    return <>
        <button ref={triggerRef} type="button" aria-expanded={isOpen} onClick={() => setIsOpen(open => !open)}>
            Filters
        </button>
        <FilterPanel
            isOpen={isOpen}
            anchorRef={triggerRef}
            onClose={() => setIsOpen(false)}
            filters={filters}
            filterValues={state.filterValues}
            rangeValues={state.rangeValues}
            customValues={state.customValues}
            expandedFilterKey={state.expandedFilterKey}
            onFilterToggle={state.handleToggleFilter}
            onFilterClear={state.handleClearFilter}
            onRangeChange={state.handleRangeChange}
            onCustomValueChange={state.handleCustomValueChange}
            onExpandedFilterChange={state.setExpandedFilterKey}
            search={search}
            onSearchChange={setSearch}
        >
            <FilterEditor filterKey="minimumBattery">
                {({ value, onChange }) => (
                    <input type="number" aria-label="Minimum battery percent"
                        value={typeof value === 'number' ? value : ''}
                        onChange={event => onChange(event.target.value === '' ? undefined : Number(event.target.value))} />
                )}
            </FilterEditor>
        </FilterPanel>
        <StationList statuses={statuses} minimumBattery={minimumBattery} search={search} />
    </>;
}
```

`StationList` stands for the host's view, which passes the criteria as query arguments; a view over loaded data can filter directly instead, as in the FilterPanel section of [typescript.md](typescript.md).

## EventsView on its own

```tsx
import { EventsView } from '@cratis/components/TimeMachine';
import type { Event as HistoryEvent } from '@cratis/components/TimeMachine';

export function StationEvents({ events }: { events: HistoryEvent[] }) {
    return <div className="time-machine station-events">
        <EventsView events={events} />
    </div>;
}
```

```css
.time-machine.station-events { height: 25rem; }
```

The `time-machine` class supplies the history theme, positioning and clipping; a height alone lets the absolutely positioned timeline escape the wrapper and lose its colors. Nothing is highlighted outside a TimeMachine; events render in the order given.
