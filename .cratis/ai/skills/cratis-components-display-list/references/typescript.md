<!-- cratis-ai-managed: skills/cratis-components-display-list/references/typescript.md -->
# Display query-backed rows in TypeScript (React)

## Contents

- Imports
- DataPage
- Toolbar actions
- Details pane
- Selection
- Read next



Names (`AllShipments`, `Shipment`, `SearchShipments`, host callbacks) and generated import paths are illustrative; use the application's generated proxies and its domain language.

## Imports

```tsx
import { DataPage, Column, type DataPageSelection, type IDetailsComponentProps } from '@cratis/components/DataPage';
import { DataTableForQuery, DataTableForObservableQuery, DataTableCore, TablePaginator, DataTableStatus, resolveDataTableStatus } from '@cratis/components/DataTables';
import { CratisComponentsProvider } from '@cratis/components';
```

`Column` is the same component from either entry point. `MenuItems`, `MenuItem` and `Columns` are also named exports of `@cratis/components/DataPage`. Render pages under the `Arc` provider and `CratisComponentsProvider`.

## DataPage

Pass the generated query **class**, a stable `dataKey`, and one `Column` per value. Give `DataPage` its type arguments (query, row, arguments; `object` for a query without parameters) so `item`, `event.value` and `body` rows are typed; otherwise rows are typed as `object`.

```tsx
import { DataPage, Column } from '@cratis/components/DataPage';
import { AllShipments } from './generated/Shipping/Tracking/AllShipments';
import type { Shipment } from './generated/Shipping/Tracking/Shipment';

export const Shipments = () => (
    <DataPage<AllShipments, Shipment, object>
        query={AllShipments}
        title="Shipments"
        emptyMessage="No shipments yet"
        dataKey="id"
        globalFilterFields={['reference', 'destination.city']}
        tablePt={{ table: { 'aria-label': 'Shipments' } }}
    >
        <DataPage.Columns>
            <Column field="reference" header="Reference" sortable />
            <Column field="destination.city" header="City" sortable filter />
            <Column<Shipment> field="weight" header="Weight" dataType="numeric" sortable filter
                body={(row) => `${row.weight.toFixed(1)} kg`} />
        </DataPage.Columns>
    </DataPage>
);
```

`body` formats the cell while `field` keeps sorting and filtering on the raw value. Inside an existing `<main>`, add `landmark={false}`.

## Toolbar actions

Declare `DataPage.MenuItem` directly inside `DataPage.MenuItems`, give each one the page's row type, and narrow on `selectionMode` before reading the row. `icon` takes a component type that accepts `className` (for example an icon from an icon library), never an element.

```tsx
<DataPage.MenuItems>
    <DataPage.MenuItem label="Register" icon={PlusIcon} command={() => openRegisterDialog()} />
    <DataPage.MenuItem<Shipment>
        label="Open"
        disableOnUnselected
        command={(selection) => {
            if (selection.selectionMode === 'single' && selection.selectedItem) onOpen(selection.selectedItem.id);
        }}
    />
    <DataPage.MenuItem<Shipment>
        label="Cancel shipment"
        disableOnUnselected
        disabled={(selection) => selection.selectionMode === 'single' && selection.selectedItem?.status === 'delivered'}
        command={(selection) => { if (selection.selectionMode === 'single' && selection.selectedItem) confirmCancel(selection.selectedItem); }}
    />
</DataPage.MenuItems>
```

`onOpen`, `openRegisterDialog` and `confirmCancel` are the host's callbacks. `command` is not awaited: an async action handles its own failure and blocks repeated submission while pending.

## Details pane

```tsx
const ShipmentDetails = ({ item }: IDetailsComponentProps<Shipment>) => (
    <section aria-label="Shipment details">
        <h2>{item.reference}</h2>
        <TrackingNotes key={item.id} shipmentId={item.id} />
    </section>
);

<DataPage<AllShipments, Shipment, object> query={AllShipments} title="Shipments" emptyMessage="No shipments yet"
    dataKey="id" detailsComponent={ShipmentDetails}>
```

Key a stateful child by the row identity (`TrackingNotes` here) so its state resets when another row is selected. Pass `onRefresh` on `DataPage` only if the details component needs a host callback; DataPage forwards it unchanged.

## Selection

Controlled single selection must store every proposal, including `null` and a refreshed replacement row:

```tsx
const [selected, setSelected] = useState<Shipment | null>(null);

<DataPage<AllShipments, Shipment, object> /* … */ selection={selected} onSelectionChange={(event) => setSelected(event.value)}>
```

`event.originalEvent` is absent when the change comes from a refresh. Multiple selection adds a selection column and reads the set:

```tsx
const [picked, setPicked] = useState<Shipment[]>([]);

<DataPage<AllShipments, Shipment, object> /* … */ selectionMode="multiple" selectedItems={picked} onSelectedItemsChange={setPicked}>
    <DataPage.MenuItems>
        <DataPage.MenuItem<Shipment> label="Archive" disableOnUnselected command={(selection) => {
            if (selection.selectionMode === 'multiple') archive(selection.selectedItems.map((shipment) => shipment.id));
        }} />
    </DataPage.MenuItems>
    <DataPage.Columns>
        <Column selectionMode="multiple" />
        <Column field="reference" header="Reference" />
    </DataPage.Columns>
</DataPage>
```

The same selection props work on `DataTableForQuery` and `DataTableForObservableQuery`.

## Read next

- [`typescript-query.md`](typescript-query.md) — read when passing query arguments, using a server query, or checking the types and topic references.
