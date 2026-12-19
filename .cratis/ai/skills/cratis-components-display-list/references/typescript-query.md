<!-- cratis-ai-managed: skills/cratis-components-display-list/references/typescript-query.md -->
# Query arguments and server queries for a list in TypeScript


## Query arguments

Generated queries with parameters export a `<Query>Parameters` type:

```tsx
<DataPage<ShipmentsForCarrier, Shipment, ShipmentsForCarrierParameters>
    query={ShipmentsForCarrier}
    queryArguments={{ carrierId }}
    title="Carrier shipments"
    emptyMessage="No shipments for this carrier"
    dataKey="id"
>
```

While a required argument such as `carrierId` has no value, nothing is requested.

## Server query

Define the server query once at module scope. `toArguments` receives each applied filter as a value **and** a match mode; translate both into typed arguments, or a mode the query cannot express silently behaves like another (here Not equals would otherwise send the same request as Equals).

```tsx
import {
    DataTableFilterMatchMode, type DataTableFilterConstraint, type DataTableServerQuery,
} from '@cratis/components/DataTables';

const shipmentSearch: DataTableServerQuery<SearchShipmentsParameters> = {
    toArguments: ({ filters, globalFilter }) => {
        const { value, matchMode } = (filters.status ?? {}) as Partial<DataTableFilterConstraint>;
        const status = value == null ? undefined : String(value);
        const excludes = matchMode === DataTableFilterMatchMode.NotEquals;
        return {
            status: excludes ? undefined : status,
            excludedStatus: excludes ? status : undefined,
            search: globalFilter === '' ? undefined : globalFilter,
        };
    },
    sortFields: { 'destination.city': 'destinationCity' },
};

const statusOptions = [
    { label: 'In transit', value: 'inTransit' },
    { label: 'Delivered', value: 'delivered' },
];

<DataTableForQuery<SearchShipments, Shipment, SearchShipmentsParameters>
    query={SearchShipments}
    serverQuery={shipmentSearch}
    emptyMessage="No matching shipments"
    dataKey="id"
    globalFilterFields={['reference']}
>
    <Column field="reference" header="Reference" sortable />
    <Column field="status" header="Status" filter filterOptions={statusOptions} />
    <Column field="destination.city" header="City" sortable />
</DataTableForQuery>
```

The query declares `status`, `excludedStatus` and `search` as optional parameters and applies each one that has a value before Arc sorts and pages: keep rows whose status equals `status`, drop rows whose status equals `excludedStatus`, and keep rows whose reference contains `search`. It returns a result Arc can sort and page (see `cratis-arc-page-query` where installed). `globalFilterFields` is still needed to show the search box. `DataPage` takes the same `serverQuery` prop.

A `sortFields` value (or the column `field` when unlisted) is sent as the server's sort field, so make it one top-level property of the returned rows, never a dotted path. The .NET host converts the camelCase name to PascalCase and sorts by that top-level property; the Node host uses the name exactly as sent and rejects anything that is not a plain identifier. Map a nested or renamed column to a flat property the query returns, as `destination.city` → `destinationCity` above.

## Avoid

- Calling `AllShipments.use()` next to a DataPage or query table for the same rows; the surface already runs the query.
- Identifying a row by a display value or row position; use `dataKey` and the row's identity.
- Wrapping `DataPage.MenuItem` in fragments or components; only direct children become buttons.
- Passing an icon element (`icon={<PlusIcon />}`) instead of the component type.

## Types

From `@cratis/components/DataPage`: `DataPageProps`, `MenuItemProps`, `MenuItemsProps`, `ColumnsProps`, `IDetailsComponentProps`, `DataPageSelection`, `ColumnProps`.

From `@cratis/components/DataTables`: `ColumnProps`, `DataTableCoreProps`, `DataTableForQueryProps`, `DataTableForObservableQueryProps`, `DataTableMobileLayoutProps`, `DataTableServerQuery`, `DataTableServerQueryState`, `DataTableFilterMeta`, `DataTableFilterEntry`, `DataTableFilterConstraint`, `DataTableOperatorFilterConstraint`, `DataTableFilterMatchMode` (a constant object and its type), `DataTableFilterMatcher`, `DataTableCustomFilterMatchMode`, `DataTableFilterMatcherRegistration`, `ColumnFilterDataType` (`'text' | 'numeric' | 'date' | 'boolean'`), `ColumnFilterOption`, `ColumnFilterElement`, `ColumnFilterElementOptions`, `ColumnFilterMenuProps`, `ColumnFilterMenuLabels`, `ColumnFilterMenuParts`, `TablePaginatorProps`, `TablePaginatorParts`, `PaginatorPageItem`, `DataTableParts`, `DataTableSort`, `DataTableSelectionChangeEvent`, `DataTableRowClickEvent`, `QueryStatusFlags`. Enums: `DataTableStatus`, `DataTableRowProcessing`, `DataTableSortDirection`.

## Topic references

- [typescript-datatables.md](typescript-datatables.md): query tables, `DataTableCore` with `TablePaginator`, rows from a view model, server-driven `DataTableCore`, column filters, `ColumnFilterMenu`, custom matchers, mobile cards, and provider texts and icons.
- [typescript-custom-panel.md](typescript-custom-panel.md): read when the screen needs a query's values rather than a table (a count, a summary, custom cards) and must show the same unauthorized, failed, loading and ready states as the tables.
