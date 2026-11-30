<!-- cratis-ai-managed: skills/cratis-components-display-list/references/server-query.md -->
# Server paging and selection

Pass the generated query class to DataPage, not an array fetched elsewhere. Without server query configuration, filtering and sorting the loaded page cannot answer questions about the entire collection. Set `serverQuery.toArguments` to map `globalFilter` and column filters into the generated arguments. Use `serverQuery.sortFields` if the UI field names differ from the server fields. Apply the filters on the server and return an `IQueryable` or use MongoDB `Observe` so Arc can sort and page the filtered result. Verify that changing filters takes the user back to the first page. Test with a matching row that begins outside the loaded page.

Keep selection by stable `dataKey`. When the refreshed page arrives accept the replacement item (or `null`) from the controlled selection callback. Ignoring the proposal leaves the old author visible in details after removal. Verify that rows from old arguments are not shown as results for the new arguments. A details refresh callback belongs to the host and does not by itself refetch the table; pass an observable query constructor for a live list.

## Numbered pages and local matchers

`pageLinks` is off by default. Set `pageLinks={true}` for the standard numbered buttons. If readers need to see two pages on each side of the current page, use `pageLinks={{ siblings: 2 }}`; the boundary count stays at its default. Localize the accessible numbered-button name and visible range through `paginatorAriaLabels={{ page: pageLabel, range: rangeLabel }}` on `DataPage` (standalone `TablePaginator` uses `ariaLabels`). The callbacks receive one-based numbers. Set shared defaults in the Components provider's `messages.paginator`.

For custom client filtering, import `registerDataTableFilterMatcher` from `@cratis/components/DataTables`. Register before mounting the table and unregister on teardown; do not register from render. For example, where the host owns table startup and disposal:

```ts
const prefix = registerDataTableFilterMatcher('library.namePrefix',
    (value, filter) => typeof value === 'string' && typeof filter === 'string' && value.startsWith(filter));
const defaultFilters = { name: { value: 'A', matchMode: prefix.matchMode } };
// Pass defaultFilters to the table. After its final unmount:
prefix.unregister();
```

Keep the matcher function stable if multiple owners share its name. For server paging, map filter intent to server arguments instead of applying a client matcher to one page.
