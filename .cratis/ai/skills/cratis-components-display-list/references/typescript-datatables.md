<!-- cratis-ai-managed: skills/cratis-components-display-list/references/typescript-datatables.md -->
# DataTables in TypeScript (React)

## Contents

- Query tables
- DataTableCore with TablePaginator
- Rows from a view model
- Server-driven DataTableCore
- Column filters
- ColumnFilterMenu in a custom header
- Custom matchers
- Mobile cards
- Provider texts and icons

Import from `@cratis/components/DataTables` unless noted. Names are illustrative.

## Query tables

`DataTableForQuery` (snapshot) and `DataTableForObservableQuery` (live) take the same props; `Column` markers are direct children. Name the table through the `table` part.

```tsx
<DataTableForObservableQuery<ShipmentsForCarrier, Shipment, ShipmentsForCarrierParameters>
    query={ShipmentsForCarrier}
    queryArguments={{ carrierId }}
    emptyMessage="No shipments for this carrier"
    dataKey="id"
    pt={{ table: { 'aria-label': 'Carrier shipments' } }}
    pageLinks
>
    <Column field="reference" header="Reference" sortable />
    <Column field="status" header="Status" />
</DataTableForObservableQuery>
```

## DataTableCore with TablePaginator

Use this when the host runs the query itself, for example with another page size. A snapshot query's paged hook returns the result, perform, set-sorting, set-page and set-page-size delegates in that order; an observable query's has no perform, so set-page is third. Derive `status` with `resolveDataTableStatus(result)`, the mapping the query tables use, so a settled failure never renders as an empty success (the order is in [typescript-custom-panel.md](typescript-custom-panel.md)). A snapshot query that was not sent because a required argument is missing also settles as unsuccessful; show it as waiting (for example `emptyMessage` with Ready) rather than failed. `TablePaginator` only reports page requests; the current page and totals come from the result.

```tsx
const [result, , , setPage] = AllReadings.useWithPaging(50);

<DataTableCore<Reading> data={result.data} dataKey="id" emptyMessage="No readings" status={resolveDataTableStatus(result)}
    pt={{ table: { 'aria-label': 'Readings' } }}>
    <Column field="sensor" header="Sensor" sortable />
    <Column field="value" header="Value" dataType="numeric" filter />
</DataTableCore>
{result.paging.totalPages > 1 && (
    <TablePaginator page={result.paging.page} pageCount={result.paging.totalPages} onPageChange={setPage}
        totalItems={result.paging.totalItems} pageSize={50} pageLinks={{ siblings: 2 }} />
)}
```

A page that was not loaded before starts from an empty result without paging, so the paginator hides until it arrives, as on the query tables. The paged hook is covered by `cratis-arc-react-bind-slice`. Without `selectionMode`, `DataTableCore` rows are not selectable; use `onRowClick` (`{ data, index }`) to react to activation. `rowClassName={(row) => …}` adds a class per row, and `scrollable` with `scrollHeight="24rem"` bounds the body while the header stays visible.

## Rows from a view model

`DataTableCore` filters and sorts again only when `data` is a new array. An observable view-model collection changed in place keeps its identity, so pass a fresh plain copy made inside the observed render:

```tsx
export const Readings = withViewModel(ReadingsViewModel, ({ viewModel }) => (
    <DataTableCore<Reading> data={viewModel.readings.slice()} dataKey="id" emptyMessage="No readings">
        <Column field="sensor" header="Sensor" sortable />
    </DataTableCore>
));
```

`withViewModel` comes from `@cratis/arc.react.mvvm` and renders inside an observer, so reading the collection there re-renders on change (see `cratis-arc-react-separate-view-model` where installed).

## Server-driven DataTableCore

Control sort, filters and search, send them with the host's own query, and stop local processing:

```tsx
const [sort, setSort] = useState<DataTableSort | null>(null);
const [filters, setFilters] = useState<DataTableFilterMeta>({});
const [search, setSearch] = useState('');

<DataTableCore<Reading>
    data={rows}
    emptyMessage="No readings"
    rowProcessing={DataTableRowProcessing.None}
    sort={sort} onSortChange={setSort}
    filters={filters} onFilter={setFilters}
    globalFilter={search} onGlobalFilterChange={setSearch}
    globalFilterFields={['sensor']}
>
```

`sort` is `{ field, direction: DataTableSortDirection.Ascending | DataTableSortDirection.Descending }` or `null` for unsorted.

## Column filters

Known values become a list that offers only equals and not equals; a saved constraint with another mode opens as equals and stays applied until the user applies the draft:

```tsx
<Column
    field="status"
    header="Status"
    filter
    filterOptions={[
        { label: 'In transit', value: 'inTransit' },
        { label: 'Delivered', value: 'delivered' },
    ]}
/>
```

Start with a filter applied through `defaultFilters` (one constraint per field):

```tsx
defaultFilters={{ status: { value: 'inTransit', matchMode: DataTableFilterMatchMode.Equals } }}
```

A custom value editor receives the draft and the actions; it does not apply until `onApply`:

```tsx
<Column field="weight" header="Weight" dataType="numeric" filter
    filterElement={({ field, value, onChange, onApply }) => (
        <input type="number" aria-label={`Filter ${field}`} value={(value as number | undefined) ?? ''}
            onChange={(event) => onChange(event.target.valueAsNumber)}
            onKeyDown={(event) => { if (event.key === 'Enter') onApply(event); }} />
    )} />
```

The options also carry `matchMode`, `onMatchModeChange` and `onClear`. Per-column texts go in `filterLabels` (for example `{ apply: 'Use', clear: 'Reset' }`), and popup parts in `filterPt`.

## ColumnFilterMenu in a custom header

The popup alone; the host stores the constraint and applies it (for example through controlled `filters`):

```tsx
const [constraint, setConstraint] = useState<DataTableFilterConstraint>();

<ColumnFilterMenu field="status" constraint={constraint} filterOptions={statusOptions}
    onApply={setConstraint} onClear={() => setConstraint(undefined)} />
```

## Custom matchers

Register once at module scope, before any table mounts; never inside render.

```tsx
const withinRange = registerDataTableFilterMatcher('logistics.withinRange', (value, filter) =>
    typeof value === 'number' && typeof filter === 'number' && value <= filter);

defaultFilters={{ distance: { value: 50, matchMode: withinRange.matchMode } }}
```

The matcher receives the row value, the filter value and the locale. Use the returned `matchMode` in `defaultFilters`, controlled `filters`, or a `filterElement` that calls `onMatchModeChange`. Call `withinRange.unregister()` (or `unregisterDataTableFilterMatcher(withinRange)`) where the registration's owner is torn down, such as a spec. Custom matchers run on loaded rows only.

## Mobile cards

```tsx
<DataTableForQuery<AllShipments, Shipment, object> query={AllShipments} emptyMessage="No shipments yet"
    dataKey="id" mobileLayout="cards" mobileBreakpoint={480}>
```

Card parts (`cards`, `card`, `cardLabel`, `cardValue`, `cardControls`, `cardStatus`) are styled through `pt`. DataPage takes the same `mobileLayout` and `mobileBreakpoint`.

## Provider texts and icons

Set product-wide texts and icons once on the provider from `@cratis/components`; per-component props (`loadingMessage`, `paginatorAriaLabels`, `filterLabels`, …) override them.

```tsx
<CratisComponentsProvider value={{
    messages: {
        dataTable: { loading: 'Fetching…', filteredEmpty: 'Nothing on this page matches' },
        paginator: { range: (start, end, total) => `${start}–${end} of ${total}` },
        columnFilter: { apply: 'Use filter' },
    },
    icons: { sortAscending: <ArrowUpIcon />, sortDescending: <ArrowDownIcon /> },
}}>
```

`defaultColumnFilterMenuLabels` holds the built-in English filter texts, for building localized ones.
