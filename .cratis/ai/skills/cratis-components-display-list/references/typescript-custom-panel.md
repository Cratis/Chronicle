<!-- cratis-ai-managed: skills/cratis-components-display-list/references/typescript-custom-panel.md -->
# Custom panel over a query in TypeScript (React)

## Contents

- When to use it
- Default: the query hook and the tables' state order
- What each state shows
- Avoid

Names (`AllShipments`) and generated import paths are illustrative.

## When to use it

Use this when the screen needs the query's values rather than a table: a count, a summary, custom cards. Call the hook on the generated query and render the values yourself. For rows in a table, use DataPage or a query table instead; they run the query and show these states themselves.

The hook itself (arguments, conditional queries, paging, Suspense) is covered by `cratis-arc-react-bind-slice`, `references/typescript-queries.md`. This reference covers only how a custom panel shows the same states as the tables.

## Default: the query hook and the tables' state order

`resolveDataTableStatus` from `@cratis/components/DataTables` turns a query result into a `DataTableStatus` with the mapping the query tables use. It accepts the result of a snapshot or an observable query hook.

```tsx
import { DataTableStatus, resolveDataTableStatus } from '@cratis/components/DataTables';
import { AllShipments } from './AllShipments';

export const ShipmentCount = () => {
    const [shipments] = AllShipments.use();
    const status = resolveDataTableStatus(shipments);
    const hasValues = shipments.isReady && shipments.isSuccess;

    if (status === DataTableStatus.Unauthorized) return <p role="alert">You do not have access to shipments.</p>;
    if (status === DataTableStatus.Failed) return <p role="alert">Shipments could not be loaded.</p>;
    if (status === DataTableStatus.Loading && !hasValues) return <p role="status">Loading shipments…</p>;

    return <p aria-busy={status === DataTableStatus.Loading}>{shipments.data.length} shipments</p>;
};
```

The function checks the result in this order and returns the first match:

| Order | Result | Status |
| --- | --- | --- |
| 1 | `isAuthorized` is false | Unauthorized |
| 2 | `hasExceptions` is true, or `isValid` is false | Failed |
| 3 | `isPerforming` is true, or `isReady` is false | Loading |
| 4 | `isSuccess` is false | Failed |
| 5 | Anything else | Ready |

A panel that branches on the flags by hand must keep this order: a result that is unauthorized, has exceptions or is invalid is shown as denied or failed even while it is still performing. `isSuccess` being false is different: while the query is performing it is Loading, and only on a settled result is it a failure (never an empty result).

`QueryStatusFlags` (same import) is the parameter type, for a helper of your own that takes a result.

## What each state shows

- **Unauthorized, Failed:** a message instead of the values. Never show server exception text to the user.
- **Loading before a result** (`isReady` is false): a loading indicator. The first result of a query, and of a new argument set that is not cached, is not ready: it is loading, never zero items. Test `isReady`, not `hasData`: a single-item query starts from an empty placeholder object, which `hasData` counts as data, so the panel would render blank values. `hasData` only tells you whether a collection holds items.
- **Loading with a successful result** (`isReady` and `isSuccess` are both true): keep the values on screen and mark them busy. This is a rerun, for example after the snapshot hook's perform delegate is called.
- **Loading with an unsuccessful result** (`isReady` is true, `isSuccess` is false): a loading indicator. This is a retry after a settled failure, such as a response that could not be read. Its data is the query's default value, not a result, so showing it would read as zero items.
- **Ready:** the values. Show the empty text only here, when the successful result holds no items.

To refresh the same request, pass the perform delegate the arguments the hook was given. The delegate sends only the arguments it receives, so call it without arguments only for a query that takes none; a query with a required argument fails when refreshed that way. Called with other arguments it keeps the previous values on screen while the new request runs. Pass changed arguments to the hook instead, so a new selection shows loading and not the previous selection's values.

A query that still waits for a required argument is not one of these states. Check the argument first and show a prompt before reading the result (the conditional form is in `cratis-arc-react-bind-slice`, `references/typescript-queries.md`). The result alone cannot tell you: without its required argument a snapshot query resolves to Failed and an observable one stays Loading, and a conditional query that is switched off resolves to Ready with the query's default value.

## Avoid

- Treating a result that is not ready as an empty one ("0 shipments" while the first result is pending).
- Showing the empty text for a failed or unauthorized result.
- Checking loading before unauthorized and failed.
- Replacing a successful result's values with a loading indicator on every refresh.
- Keeping the values on screen while a failed result is retried.
- Calling the perform delegate without arguments on a query that takes arguments.
- Using `hasData` to decide whether a single-item result has arrived.
- Passing a new selection's arguments to the perform delegate instead of to the hook.
