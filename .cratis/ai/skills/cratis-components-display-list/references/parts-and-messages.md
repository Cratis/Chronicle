<!-- cratis-ai-managed: skills/cratis-components-display-list/references/parts-and-messages.md -->
# DataTables parts, messages, icons and deprecated options

Pass-through parts style or label one element of a surface (the `pt` options); provider messages and icons set product-wide texts and glyphs once, and a per-component option overrides them where one surface differs.

| Group | Names |
| --- | --- |
| Table parts (`pt`, `tablePt`) | root, search, searchInput, tableContainer, table, head, headerRow, headerCell, body, row, cell, emptyRow, emptyCell, loadingRow, loadingCell, failureRow, failureCell; cards, card, cardLabel, cardValue, cardControls, cardStatus. |
| Paginator parts (`pt`, `paginatorPt`) | root, range, info, pages, page, ellipsis, first, previous, next, last. |
| Column filter parts (`filterPt`, `ColumnFilterMenu` `pt`) | trigger, popover, menu, matchMode, input, actions, clear, apply. |
| Provider `dataTable` messages | selectRow, selectAllRows, sortAscending, sortDescending, search, searchAriaLabel, loading, failed, unauthorized, filteredEmpty, filteredEmptyServer. |
| Provider `paginator` messages | navigation, first, previous, next, last, page, pages, range. |
| Provider `columnFilter` messages | filterTriggerAriaLabel, valueAriaLabel, matchModeAriaLabel, matchModeLabel, clear, apply, true, false. |
| Provider icons | sortAscending, sortDescending, previous, next. |

The `table` part is where the table gets its accessible name. Page-name and range messages receive one-based numbers. The provider has further icons for other components; these are the ones DataTables use.

Deprecated options have no effect; omit them, and remove them when editing existing screens:

- `DataTableCore`, `DataTableForQuery`, `DataTableForObservableQuery`: `ptOptions`, `unstyled`.
- `DataTableForQuery`, `DataTableForObservableQuery`, DataPage: `clientFiltering`, `paginatorPtOptions`.
- DataPage: `tablePtOptions`, `tableUnstyled`, `menubarPtOptions`, `menubarUnstyled`.
- `TablePaginator`: `ptOptions`.
