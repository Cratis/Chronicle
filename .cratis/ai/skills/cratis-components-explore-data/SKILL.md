---
name: cratis-components-explore-data
description: Use when people need to explore an already-loaded collection as a faceted, zoomable card grid (PivotViewer), narrow any view with a standalone faceted filter panel (FilterPanel), or step through supplied past versions of one record and their events (TimeMachine). Not for a table with column filters, selection or server paging (use cratis-components-display-list), nor for producing the history itself (use cratis-chronicle-project-view).
compatibility: Requires react and @cratis/components; PivotViewer also requires the pixi.js peer.
---
<!-- cratis-ai-managed: skills/cratis-components-explore-data/SKILL.md -->

# Explore collections, facets and history

## Contents

- When to use it
- How it behaves
- Default path
- Capability catalog
- Choosing off the default path
- Checks

Three Cratis Components surfaces cover exploration. Each owns its interaction and rendering; the application owns loading, authorization and what a selection means. None fetches data, pages a server or reads Chronicle. Names in examples are illustrative.

Read `references/<language>.md` for the project's SDK (Node server `package.json` → typescript); only the project's languages are installed. Cratis Components is a React library, so the frontend always uses the TypeScript reference, whatever SDK serves its queries.

## When to use it

| Surface | Choose this when | Not when |
|---|---|---|
| **PivotViewer** (default) | People compare a bounded, loaded collection by sorting, grouping, filtering and zooming over cards, then open one item's details. | Keyboard or screen-reader users must reach individual items and no other view of the data exists: cards are canvas drawings and cannot be focused. |
| **FilterPanel** | Another view (list, table, map) needs option, range, date-range or custom facets in a dropdown; the host applies them. | Table column filters or a DataPage search already cover it (`cratis-components-display-list`). |
| **TimeMachine** | People step through supplied versions of one record, oldest to newest, with the events behind each. | Only the current state matters. It never builds history; a query supplies the versions. |

Filtering the complete server result belongs in query arguments; a loaded-collection filter never sees unloaded pages.

## How it behaves

**PivotViewer**

- Holds all of `data` in the browser and filters, groups and sorts it in a Web Worker (main thread when none exists). The worker copies every item, so items must be structured-cloneable (no functions) and lean.
- The store rebuilds when the `data` identity, a key or a `getValue` function changes; a changed label, formatter or sorter alone does not. Keep definitions stable.
- Only cards near the viewport are drawn; scrolling never fetches. Cards show only text (a title plus label/value lines paired by position) at a fixed size, truncated with an ellipsis.
- **Collection view** (initial) is one grid sorted by the active dimension; **Grouped view** makes one column per value with a count; **Sort by** changes the active dimension.
- A dimension's first non-missing value decides its kind: text or boolean → one group per value; number or date → up to ten equal-width ranges. Missing values get their own column only in text dimensions.
- Column labels show the raw group value: text as returned, booleans as `true`/`false`, a range as its unformatted lower bound (a date as milliseconds). `formatValue` does not change them. Clicking a text or boolean label narrows to that column; a numeric or date label narrows nothing. For readable, clickable buckets (price bands, months, Yes/No), return preformatted, sortable text from `getValue`.
- Option selections combine with OR within a filter and AND across filters, and narrow only text and boolean values. Ranges include both endpoints. Computed option counts come from `data`, most frequent first, honoring the other filters but not the filter's own selection.
- Search lives in the filter panel, so it needs a filter. It is a case-insensitive substring match over `searchFields` values (arrays as comma-joined text). Each accessor's path is read from its source text, so write plain property access (see PivotViewer in your language reference); computed accessors match nothing.
- Selection holds the clicked object, and the drawer keeps rendering it after a refetch. To place it among replacement objects (switching cards, closing the drawer), the viewer matches by reference, then `getItemId`, else a text or numeric `id`; it passes index 0 for the stale object, so an index-based extractor finds the wrong item.
- Zoom runs 10–300% (slider, buttons, editable percentage, Ctrl/Meta + wheel, pinch); dragging pans. Selecting a card centers it and opens the detail drawer; closing the first selection restores the previous zoom and scroll. Switching view clears the selection. Escape closes the filter panel, not the drawer.
- The drawer heading is the item's `name`, else its `type`, else "Event", never the card title. Without `detailRenderer` the drawer lists event-shaped fields (`type`, `occurred`, `content`). `detailRenderer` is called as a plain function, not mounted: it must not call hooks.
- Toolbar and panel are native controls; the card area is one focusable region, cards are not. View state lasts only while mounted and is neither controlled nor persisted.
- It fills its parent, sets no height and relayouts when the container resizes. Server rendering gives a structural fallback; the canvas starts after hydration, so only a real browser exercises drawing, resizing, zoom and keyboard use.

**FilterPanel**

- A controlled, non-modal dialog anchored to a trigger. It never filters: it reports option toggles, ranges, custom values and search text for the host to store and apply.
- It renders inside the enclosing Cratis dialog when the trigger sits in one, keeping the modal's focus scope; otherwise in the provider's overlay container (the document body by default). While that container is unavailable or the trigger unmounted, it renders nothing and waits; it never falls back to the body.
- Opening moves focus in, untrapped. Unhandled Escape closes it and refocuses the anchor; an outside press closes it without moving focus.
- Group kind follows `type`: options (default) as a single-select radio group, or checkboxes with `multi`; `number` and `date` with a `numericRange` as a histogram range; `custom`, or any group with a matching editor, as host UI. Option search appears when options overflow.

**TimeMachine**

- Navigates by array index and never sorts: order versions oldest first. `currentVersionIndex` is read once at mount.
- **Read model view**: stacked version cards, a date timeline, previous/next buttons and wheel stepping (the page does not scroll under the pointer, except inside a card). A card's back shows its events. Hovering or focusing a timeline entry previews; clicking a card selects.
- **Events view**: every version's events in version order on one timeline, neither re-sorted nor de-duplicated; the selected version's events (by `sequenceNumber`) are highlighted.
- Timestamps must be dates, not strings. The version timeline uses the provider's `formatLocale` or the nearest React Aria locale. Event timestamps and dates in `Properties` use the provider's `formatLocale`, then its `locale`, then the browser locale.
- Its root is full viewport height with its own dark theme as `--tm-*` custom properties on that root; set a height in host CSS to embed it. No loading, error or empty state; no document-level shortcuts.
- `ReadModelView` and `EventsView` fill their nearest positioned ancestor and find `--tm-*` only inside a TimeMachine root. Alone, wrap them in a positioned element with a bounded height and hidden overflow that declares the `--tm-*` properties (see Standalone wrapper in your language reference); a height alone lets them escape and lose their colors.

## Default path

**PivotViewer over a loaded collection**

1. Load a bounded collection with a query whose arguments already narrow it (`cratis-arc-react-bind-slice`).
2. Install the `pixi.js` peer at the range `@cratis/components` declares, as one copy shared with Components. Import from the component's subpath (the package root is setup-only); load tokens and component styles (`cratis-components-theme-application`). Done when the lockfile resolves one Pixi version.
3. Give the parent an explicit height and a column flex layout. Done when cards show, not a zero-height strip.
4. Items with a stable domain `id` (text or number) need nothing; otherwise supply `getItemId` returning a stable domain key from the item, never the index.
5. Define dimensions (`key`, `label`, `getValue`) returning preformatted, sortable text for categories, bands and periods. Set `defaultDimensionKey` when the first is not the best first comparison.
6. Return plain text from `cardRenderer`. From `detailRenderer`, return a component keyed by item identity that holds interactive content (a button running a command) and receives the close callback. After a save, refresh `data` from the query and look the open item up again by its id so the drawer shows fresh values.
7. Add at least one filter and plain property accessors in `searchFields`; search needs both.
8. Set `labels.itemCount` to the domain noun; the default reads "events".

Done when: filters and search narrow the count, a card opens its own item even within a shared group, each dimension gives readable columns, and it all works in a real browser.

**FilterPanel beside a view**

1. Declare filter definitions; obtain state from `useFilterState(definitions)`.
2. Keep visibility in host state; give the trigger `aria-expanded` and pass it as the anchor.
3. Map each hook handler to its panel callback by name (the names differ; do not spread the result).
4. Apply selections, ranges, custom values and search to the loaded data, or send them as query arguments.

Done when: a selection narrows the view, each group's clear button restores it, and Escape refocuses the trigger.

**TimeMachine over supplied versions**

1. Produce versions in a query: Chronicle read-model snapshots give each historical state with its events and time (`cratis-chronicle-project-view`); return only fields the caller may read.
2. Map them oldest first to versions with a unique `id`, a date `timestamp`, a card `label` and rendered `content` (`Properties` for a flat object), plus that version's `events`.
3. Render a message instead while there are no versions; give the container a height.
4. Set `currentVersionIndex` to the last index to open on the newest; observe moves with `onVersionChange`.

Done when: previous moves to an earlier timestamp, the newest version opens first, and the events view lists the supplied events.

## Capability catalog

### PivotViewer

| Option | What / when |
|---|---|
| `data`, `dimensions`, `cardRenderer` | Required: loaded cloneable items; **Sort by** choices; per-card `title` plus optional `labels` and `values` text lines. |
| `defaultDimensionKey` | Initial dimension; the first otherwise, also when the key matches none. |
| `getItemId(item, index)` | Stable domain identity that relocates the selection after `data` is replaced; never the index. Unneeded with a stable `id`. |
| `detailRenderer(item, onClose)` | Drawer content under the built-in header and close button; plain function, no hooks. Supply it unless items are event-shaped. |
| `filters` | Facets in the filter panel; also enables the panel and search. |
| `searchFields` | Plain property accessors search matches; required for search; covers tags and other arrays filters cannot match. |
| `title`, `emptyContent`, `className` | Toolbar heading; content when nothing matches; root class. |
| `isLoading`, `loadingLabel` | Loading indicator and its status text (wins over `labels.loading`). |
| `labels` | Text: `filters`, `search`, `searchGroup(groupLabel)`, `sortBy`, `collection`, `grouped`, `zoomOut`, `zoomLevel`, `zoom(percent)`, `editZoomLevel`, `resetZoom`, `zoomIn`, `itemCount(count)`, `loading`, `viewport` (card-area name). |
| `colors` | Per-instance overrides of thirteen theme colors (names in your language reference); prefer the app theme. |

| Dimension field | What / when |
|---|---|
| `key`, `label`, `getValue(item)` | Required; the returned primitive's kind decides categories versus ranges and the column labels. |
| `formatValue(value)` | Only sets the group `label` that `sort` receives (ranges pass their lower bound); visible labels ignore it. |
| `sort(groupA, groupB)` | Orders groups (`key`, `label`, `value`, `items`, `count`); text groups otherwise sort as plain strings. |

| Filter field | What / when |
|---|---|
| `key`, `label`, `getValue(item)` | Required. A filter sharing a dimension's key shares its column and its `getValue` wins; share keys only for the same value. |
| `type` | Options (default); `number`: histogram range over loaded values; `custom`: host UI via `renderEditor`. `date` gives a plain option list with no range, active state or clear button; offer periods as text options instead. |
| `multi` | Several values of one option filter (OR); otherwise a new choice replaces the old. |
| `options` | List, order and counts as given (`key`, `label`, `value`, `count`); not recounted or sorted. Each `key` must equal the value's text. |
| `sort(optionA, optionB)` | Orders computed options. |
| `buckets` | Histogram bar count for `number`. |
| `renderEditor({ value, onChange })` | Custom mode: host UI replaces the options. The viewer passes no value, ignores `onChange` and shows no active state or clear button; the host keeps, shows and clears the state and narrows `data`. `custom` without it shows options. |

`getPropertyPath(accessor)` and `getValueByPath(item, path)` show how a search accessor resolves.

### FilterPanel and its parts

| Panel option | What / when |
|---|---|
| `isOpen`, `anchorRef`, `onClose` | Required. Host-owned visibility and the trigger it follows. |
| `filters` | Required. Definitions, one group each. |
| `filterValues`, `onFilterToggle(key, optionKey, multi)`, `onFilterClear(key)` | Required. Option selections per key. |
| `rangeValues`, `onRangeChange(key, range or none)` | Required. `[min, max]` per range filter; none clears. |
| `expandedFilterKey`, `onExpandedFilterChange(key)` | Open group: key optional (none open), callback required; store what it reports. |
| `customValues`, `onCustomValueChange(key, value)` | Custom-editor values; pass both when any filter is `custom`. |
| `search`, `onSearchChange`, `searchPlaceholder`, `searchAriaLabel` | Record search; the callback shows it; the host applies the text. |
| `aria-label`, `clearFilterAriaLabel`, `clearRangeAriaLabel` | Dialog name ("Filters" otherwise) and clear-button names. |
| `FilterEditor` children | `filterKey` plus a render function receiving `value` (unknown; narrow it) and `onChange` (undefined unsets). |

| Definition field | What / when |
|---|---|
| `key`, `label` | Required. |
| `type` | `string` (default options), `number` (histogram), `date` (histogram over millisecond values, endpoints as local date-times, selections stay numbers; needs `numericRange`), `custom` (host editor). Selectable dates (months, named periods) are text options. |
| `multi` | Checkboxes instead of single-select. |
| `options` | `key`, `label`, `value`, optional `count`. |
| `numericRange` | `min`, `max` and raw `values` or pre-counted `histogram` buckets (`start`, `end`, `count`, which win); server counts suit partial data. |
| `buckets` | Histogram bar count. |
| `searchable`, `searchPlaceholder`, `searchAriaLabel`, `autoFocus` | Force option search on/off (automatic by overflow), its text and name, focus on expand. |

| Part | What / when |
|---|---|
| `useFilterState(definitions)` | `filterValues`, `rangeValues`, `customValues`, `expandedFilterKey` (first open), `setExpandedFilterKey`, `handleToggleFilter`, `handleClearFilter`, `handleRangeChange`, `handleCustomValueChange`; not visibility or search. Rebuilds on a key-list change, keeping remaining option and range selections. |
| `CheckboxListFilter` | In-page option list: `options`, `selected`, `onToggle(optionKey)`, `multi`, `searchable`, `searchPlaceholder`, `searchAriaLabel`, `autoFocusSearch`, `emptyMessage`, `noMatchesMessage`, `name`. |
| `RangeHistogramFilter` | In-page range: `min`, `max`, `selectedRange`, `onChange`, `values` or `histogram`, `buckets`, `formatValue`, `itemsLabel`, `minimumAriaLabel`, `maximumAriaLabel`. Arrow, Home and End move handles; a bar selects its bounds. |
| Range change metadata | `onChange` also gets optional metadata: origin `user` (drags, key steps, bar clicks) and the native event, for immediate handling only. |
| `buildHistogram(values, min, max, bucketCount, provided)` | The bars a range shows (provided buckets kept); for previews and tests. |
| Provider filter messages | Provider `label` and `searchAriaLabel` name every panel and search; per-surface props win. |


### TimeMachine and its parts

| Option | What / when |
|---|---|
| `versions` | Required, oldest first: `id`, `timestamp` (date), `label`, rendered `content`, optional `events`. Keep the reference stable. |
| `currentVersionIndex` | Initial index only; remount with a new key to reopen elsewhere. |
| `onVersionChange(index)` | Selection by timeline, wheel or buttons; previews do not fire it. |
| `scrollSensitivity` | Wheel distance per step; raise it when stepping is too eager. |
| `labels` | Partial overrides: `readModelView`, `eventsView` (view switch); `previousVersion`, `nextVersion`, `showRelatedEvents`, `showReadModelSnapshot`, `scrollToTop`, `scrollToBottom` (buttons); `eventTimelineRegion`, `readModelSnapshotRegion`, `relatedEventsRegion` (regions). |

| Part | What / when |
|---|---|
| Event shape | `sequenceNumber`, `type`, `occurred` (date), `content` (flat object, shown as a table). |
| `TimelineEntry` | Exported type of one timeline stop: `id`, `timestamp` (date), `label`; no exported part takes it. |
| `Properties` | Key/value table from `data`, with `className`, `align`; nested objects show `{...}`, arrays `Array[n]`. |
| `EventsView` | Event timeline alone (nothing highlighted): `events`, `className`, complete `labels`, `pt` attributes for `timeline`, `event`, `separator`, `marker`, `connector`, `content`. `ptOptions`, `unstyled` are deprecated. Needs the standalone wrapper. |
| `ReadModelView` | Version cards alone, host-controlled: `versions`, `selectedIndex`, `hoveredIndex`, `onVersionSelect`, `onHoveringCardChange`, optional complete `labels`. Needs the standalone wrapper. |
| `defaultTimeMachineLabels` | English set to spread when overriding a few labels on the parts. |

## Choosing off the default path

- **FilterPanel instead of PivotViewer filters** when facets narrow a table, list or map, become query arguments, or need a custom editor with an active state.
- **Pre-supplied option counts** (either surface) or **pre-counted buckets** (standalone filter parts only) when counts must cover more than the loaded items.
- **A data table beside PivotViewer** when items must be reachable by keyboard or screen reader (`cratis-components-display-list`).
- **ReadModelView** when the host drives the shown version; TimeMachine's selection is uncontrolled after mount.
- **Route or storage state** when choices must survive navigation; only `defaultDimensionKey` and `currentVersionIndex` are seedable.

## Checks

- Two items in one group open two different details; after a save the open drawer shows the refreshed values.
- Column labels read as intended (no raw milliseconds or bucket bounds) and each click narrows to its column.
- A known `searchFields` value narrows the count; each option of a filter narrows it.
- Typing elsewhere does not rebuild the viewer (definitions keep identity).
- The application resolves exactly one `pixi.js` version.
- In a real browser, not a server render or simulated DOM: resizing relayouts the cards; zoom works from slider, buttons, the percentage field (Enter applies, Escape cancels) and Ctrl/Meta + wheel; toolbar, panel and drawer close work by keyboard.
- Panel state round-trips (select, clear, reopen) with view and query arguments agreeing; inside a dialog it opens within it.
- Versions run oldest first with date timestamps; standalone history parts stay in their wrapper with their colors.
- History and snapshot content expose only fields the caller may read.
