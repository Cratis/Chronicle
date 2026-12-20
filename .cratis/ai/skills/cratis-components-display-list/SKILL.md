---
name: cratis-components-display-list
description: Use when displaying live or snapshot Arc query results or local rows with DataPage, DataTables or DataTableCore, including selection, filtering, search and paging. Not for declaring or paging backend queries, custom React query markup, PivotViewer card grids, TimeMachine version history or forms that collect command input.
compatibility: Requires react, @cratis/components and @cratis/arc.react.
---
<!-- cratis-ai-managed: skills/cratis-components-display-list/SKILL.md -->

# Display query-backed rows

## Contents

- What the list surfaces are
- When to use which surface
- Default path
- How it behaves at runtime
- Capability catalog
- Limits and alternatives
- Verify

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. Cratis Components is React-only, so its props, enums, imports and examples are in the typescript reference. Names in examples are illustrative.

## What the list surfaces are

- **DataPage** is a full list screen: an action toolbar, a query-bound table with paginator and, optionally, a resizable details pane for the selected row.
- **The DataTables family** is the table alone: `DataTableForQuery` (snapshot query), `DataTableForObservableQuery` (live query) and `DataTableCore` (rows the host already holds). They share `Column`, `ColumnFilterMenu` and `TablePaginator`.

Give a query-bound surface the generated query **type**, never rows fetched elsewhere; it runs the request or subscription, pages it, reports loading and failure, and keeps the selection matched to refreshed rows. `Column` and `DataPage.MenuItem` are markers: they render nothing; their parent reads their options.

## When to use which surface

| Situation | Use |
| --- | --- |
| A routable list screen with actions, optionally details beside the table | DataPage |
| A query table inside a layout the screen owns, or one that needs mobile cards | `DataTableForQuery` (snapshot) or `DataTableForObservableQuery` (live) |
| Rows the host holds, or a query it runs itself (see `cratis-arc-react-bind-slice`) for another page size or state layout | `DataTableCore`, plus `TablePaginator` if it pages |
| Search, filters or sorting must cover the whole collection | `serverQuery` on the query-bound surface |
| Opening a record on its own screen | A DataPage action that navigates with the selected row's identity |
| A count, summary or custom cards, not a table | The query hook: `references/typescript-custom-panel.md` |
| Grouping, row expansion, multi-column sort, grouped cards, dated snapshots | An application-owned table, or `cratis-components-explore-data` (where installed) |

DataPage picks the snapshot or live table from the query type; use an observable query when the list must follow changes; DataPage cannot refetch a snapshot list. A new row shows once the query delivers it on the shown page, perhaps after its command succeeds.

## Default path

1. Load the Components stylesheet once at the application entry (see `cratis-components-theme-application` where installed); without it the details split grows to its content and clips the paginator.
2. Place DataPage under an ancestor with a definite height (viewport unit, pixel height, grid row, or a shrinkable flex child).
3. Render DataPage with `query` (the generated query type), `title`, `emptyMessage` and `dataKey` (the row's identity property, such as `id`). Add `queryArguments` when the list depends on context.
4. In `DataPage.Columns`, declare one `Column` per value with `field` and `header`; add `sortable` where readers order by it. Format values with `body`, keeping `field` so sorting and filtering still work.
5. In `DataPage.MenuItems`, declare one `DataPage.MenuItem` per action with `label` and `command`; set `disableOnUnselected` on row actions. Read the row from the selection passed to `command`.
6. To inspect the selected row beside the table, pass a `detailsComponent`; it receives `item`.
7. Name the table through the `table` part in `tablePt`; `title` is not rendered.
8. Decide the search scope: whole-collection search, filters or sorting need `serverQuery` and a query that applies them; otherwise they cover the loaded page.
9. Confirm destructive actions before running the command (see `cratis-components-coordinate-feedback` where installed).

## How it behaves at runtime

**Paging.** Query-bound tables request 20 rows per page; no option changes that. Pages are zero-based. The paginator appears only with more than one page and shows Arc's totals. A page past the last one (rows removed or narrowed) is corrected to the last page, loading meanwhile. The paginator is a named navigation; its current numbered button carries `aria-current="page"`, and focus on a button that becomes disabled moves to an enabled one.

**Arguments.** Nothing is sent until every required argument has a value (`undefined`, `null` and empty text count as missing); meanwhile a snapshot table shows `emptyMessage` and an observable table its loading row. Changing an argument reruns or resubscribes and keeps the current page.

**States.** Rerunning the same request keeps the rows, marked busy. A new page or argument set (in server mode also a sort or settled search) is a new request: it shows the loading row unless Arc still caches its result (such as a page just left), shown busy until fresh. A failed, invalid or unsuccessful query shows a failure row; an unauthorized one an access-denied row. An empty result shows `emptyMessage`; a search or filter with no matches shows `filteredEmptyMessage`, whose default says only the loaded page was searched (neutral in server mode).

**Loaded-page processing (default).** Sorting, column filters and search apply only to the 20 loaded rows; the paginator keeps the server total.

**Server mode (`serverQuery`).** Send Arc one sort field (a top-level row property) and direction. Map nested or renamed columns through `sortFields` (see Server query in your language reference). `toArguments` translates applied filters (value and match mode) and settled search text; its result overrides `queryArguments`. Translate every offered mode: Components guesses neither names nor operators. Sort, applied or cleared filters and settled search changes reset to page one; `queryArguments` changes do not. Rows render as returned; the paginator shows the filtered total. The query applies arguments and returns a sortable, pageable result (`cratis-arc-page-query` where installed).

**Selection.** Query tables and DataPage select one row by default. Click, Enter or Space selects; each row is a tab stop without arrow-key movement. Rows match by `dataKey`, otherwise by object identity, so replaced row objects lose the selection. On refresh the selected row is replaced by its fresh copy, or cleared when gone; controlled selection only receives this proposal through its callback and must accept it.

**Multiple selection.** Set `selectionMode` to multiple and add a selection `Column` for checkboxes. Click, Enter or Space toggles a row; the multiple callback receives the full set, and the details pane does not open. Select-all covers only rows visible after search and filters, and is indeterminate for a partial selection.

**Sorting, cells, search.** One column sorts at a time; a header toggles ascending and descending, never back to unsorted. Numbers compare numerically, dates by time, the rest as locale-aware text. A `field` path with a missing segment, `null` or `undefined` renders empty, anything else as text. The search box needs non-empty `globalFilterFields` (also in server mode); on the loaded page it matches the trimmed term case-insensitively inside any listed field.

**Column filters.** The popup edits a draft until Apply; Apply and Clear do not close it. The data type sets the editor and match modes, default first: text contains, starts with, ends with, equals, not contains, not equals; numeric equals, not equals, the four comparisons; date is, is not, before, after (by calendar day); boolean equals. `filterOptions` offers only equals and not equals; a saved constraint with another mode is edited as equals. Without it, a saved mode outside the list (such as a custom matcher) joins the selector. An entry without a value filters nothing.

**Toolbar.** Actions render in order and wrap in a named button group; arrows, Home, End and Tab move between enabled buttons. Only direct `MenuItem` children count; items inside fragments or wrapper components are ignored, while a condition yielding a `MenuItem` works. `disableOnUnselected` also disables on an empty set. `command` receives a frozen selection snapshot; check its mode before reading the row or the set.

**Details pane.** It mounts while a single row is selected and unmounts, losing local state, when the selection clears; another row keeps it mounted with a new `item`, so key row-specific children by identity. Preferred width is 450 px; only a pointer drags the divider, and the split does not adapt to narrow viewports.

**Host-held rows.** `DataTableCore` reprocesses rows only for a new `data` array; an observable view-model collection mutated in place shows stale rows, so pass a fresh plain copy made in the observed render (see Rows from a view model in your language reference).

**Page shell.** DataPage is a main landmark unless `landmark` is false; without a bounded ancestor it falls back to a 20rem minimum height.

**Mobile cards.** Only the DataTables components offer them: with `mobileLayout` set to cards, rows become labelled cards while the viewport (not the container) is narrower than 640 px or `mobileBreakpoint`. Switching keeps all table state and does not rerun the query.

## Capability catalog

### DataPage

| Option | What it does and when to use it |
| --- | --- |
| `query`, `title`, `emptyMessage` | Required. Generated snapshot or observable query type; page title (not rendered); empty-result text. |
| `dataKey` | Row identity property; set it whenever rows have one. |
| `queryArguments` | Generated query arguments. |
| `detailsComponent` | Beside the table for the selected row; receives `item` and `onRefresh`. |
| `onRefresh` | Passed unchanged to the details component; DataPage never refetches. |
| `landmark` | Set false inside an existing main landmark. |
| `selectionMode` | Single (default) or multiple; add a selection `Column` for checkboxes. |
| `selection`, `onSelectionChange` | Controlled or observed single selection; accept every proposal, including `null`. |
| `selectedItems`, `onSelectedItemsChange` | Controlled or observed multiple selection; the callback receives the full set. |
| `globalFilterFields`, `globalSearchPlaceholder`, `globalSearchAriaLabel` | Fields the search box searches (shows it); its placeholder and accessible name. |
| `onGlobalFilterChange` | Observes the search text. |
| `defaultFilters`, `serverQuery` | Initial column filters; server mode (see Server query). |
| `loadingMessage`, `failureMessage`, `unauthorizedMessage`, `filteredEmptyMessage` | State-row texts. |
| `pageLinks`, `paginatorAriaLabels`, `paginatorClassName`, `paginatorPt` | As TablePaginator `pageLinks`, `ariaLabels`, `className`, `pt`. |
| `tableClassName`, `tablePt` | Style the table root or parts; the `table` part names it. |
| `menubarClassName`, `menubarPt` | Style the toolbar root or its buttons' parts. |
| `actionsAriaLabel` | Toolbar accessible name (default "Actions"). |

| Marker or type | What it does and when to use it |
| --- | --- |
| `DataPage.Columns`, `DataPage.MenuItems` | DataPage `children`: wrappers for the `Column` markers and for the toolbar's items (omit only the latter). |
| `DataPage.MenuItem` `label`, `command` | Button text and accessible name; runs with the selection snapshot. |
| `DataPage.MenuItem` `icon` | Icon component **type** (not an element or CSS class); receives a spacing class name. |
| `DataPage.MenuItem` `disabled` | Boolean or pure predicate over the selection snapshot. |
| `DataPage.MenuItem` `disableOnUnselected` | Disabled while nothing is selected. |
| `DataPageSelection` | Snapshot: single mode one row or none; multiple mode a read-only set. |
| `IDetailsComponentProps` | `item` and optional `onRefresh`. |

`MenuItem` has only these five options: no nesting, separators, URLs or templates.

### Query tables (`DataTableForQuery`, `DataTableForObservableQuery`)

As on DataPage: `query`, `queryArguments`, `emptyMessage`, `dataKey`, selection and search options, `defaultFilters`, `serverQuery`, state texts, `pageLinks`, `paginatorAriaLabels`, `paginatorClassName`, `paginatorPt`. `Column` markers are direct children.

| Option | What it does and when to use it |
| --- | --- |
| `className`, `pt` | Style the table root or parts; the `table` part names it. |
| `mobileLayout`, `mobileBreakpoint` | Cards below the viewport breakpoint. |

### DataTableCore

| Option | What it does and when to use it |
| --- | --- |
| `data`, `emptyMessage` | Required. Rows to show and the empty text; `Column` markers are children. |
| `dataKey` | Row identity across replaced row objects. |
| `status` | `DataTableStatus` of a host-run query: Ready (default), Loading, Failed, Unauthorized. |
| `loadingMessage`, `failureMessage`, `unauthorizedMessage`, `filteredEmptyMessage` | State texts. |
| `selectionMode` | Single or multiple; without it rows are not selectable. |
| `selectionAriaLabel`, `selectAllAriaLabel` | Names of the row and select-all controls. |
| `onRowClick` | Row clicked or keyboard-activated; receives row and loaded-page index. |
| `rowClassName` | Extra class per row (also on cards). |
| `selection`, `onSelectionChange` / `selectedItems`, `onSelectedItemsChange` | Host-held selection: store each change and pass it back. |
| `globalFilterFields`, `globalSearchPlaceholder`, `globalSearchAriaLabel` | As on DataPage. |
| `globalFilter`, `onGlobalFilterChange` | Control or observe the search text. |
| `defaultFilters`; `filters`, `onFilter` | Initial filters; control or observe applied filters. |
| `sort`, `onSortChange` | Control or observe the sort; `null` is unsorted. |
| `rowProcessing` | `DataTableRowProcessing`: Loaded (default) filters and sorts the rows; None renders them as given. |
| `scrollable`, `scrollHeight` | Bounded scroll container; header cells stay visible. |
| `className`, `style`, `pt` | Style the root or parts. |
| `mobileLayout`, `mobileBreakpoint` | Mobile cards. |

Deprecated options ([parts-and-messages.md](references/parts-and-messages.md)) have no effect; omit them.

### Column

| Option | What it does and when to use it |
| --- | --- |
| `field` | Dotted row path for display, sorting and filtering; a typo renders empty cells. |
| `header` | Header content. |
| `body` | Cell renderer receiving the row; give `Column` the row type to type it. |
| `sortable` | Header becomes a sort button; needs `field`. |
| `filter`, `filterField` | Header gets a filter popup; filtered path when it differs from `field`. |
| `dataType` | Text (default), numeric, date or boolean editor and match modes. |
| `filterPlaceholder`, `showFilterMatchModes` | Filter value placeholder; show the match-mode selector (default true). |
| `filterOptions` | Known values (label and value) as a list; equals and not equals only; overrides `filterElement`. |
| `filterElement` | Custom value editor; receives field, draft value and mode, change handlers, apply and clear. |
| `filterLabels` | Per-column filter texts; win over provider messages, which win over English defaults. |
| `filterPt` | Parts of this column's filter popup. |
| `selectionMode` | Selection column: radio for single, checkboxes plus select-all for multiple. |
| `style`, `className`; `bodyStyle`, `bodyClassName`; `headerStyle`, `headerClassName` | Body cells; body cells on top of those; the header cell. |

### Server query

| Member | What it does and when to use it |
| --- | --- |
| `toArguments` | Required. Receives `DataTableServerQueryState` (applied filters keyed by field, settled search text) and returns query arguments. |
| `sortFields` | Column field to server sort field, when names differ. |
| `searchDebounceMilliseconds` | Pause before search is sent; 0 sends every change. Default `defaultServerQuerySearchDebounceMilliseconds` (300). |

### Filters and matchers

| Name | What it does and when to use it |
| --- | --- |
| `DataTableFilterMeta` | Filter state: field to a `DataTableFilterConstraint` (value and match mode, default contains). |
| `DataTableFilterMatchMode` | StartsWith, Contains, NotContains, EndsWith, Equals, NotEquals, In (among a list), Between (inclusive numeric pair), LessThan, LessThanOrEqual, GreaterThan, GreaterThanOrEqual, DateIs, DateIsNot, DateBefore, DateAfter. |
| `registerDataTableFilterMatcher` | Registers a process-wide matcher (row value, filter value, locale → match); returns its mode name and `unregister`. Register before mounting, never during render. |
| `unregisterDataTableFilterMatcher`, `resolveDataTableFilterMatcher` | Release a registration (safe twice); look up a matcher by name. |
| `ColumnFilterMenu` | The filter popup alone, for a custom header: `field`, `onApply`, `onClear` (required), `constraint`, `dataType`, `placeholder`, `showMatchModes`, `filterOptions`, `filterElement`, `labels`, `pt`. |
| `defaultColumnFilterMenuLabels` | Built-in English filter texts. |

Custom names start with a letter and use letters, digits, `.`, `:`, `_` or `-`; built-in names cannot be replaced. Reusing a name needs the same function; it stays registered until every owner releases it. An unregistered custom mode matches nothing. Write one constraint per field; operator entries holding several constraints are accepted only for compatibility.

### TablePaginator

| Option | What it does and when to use it |
| --- | --- |
| `page`, `pageCount`, `onPageChange` | Required. Zero-based page, count, page request; it never fetches or changes pages itself. |
| `totalItems`, `pageSize` | Show the "start–end of total" range. |
| `pageLinks` | Numbered buttons instead of the page-count report: true for one sibling and one boundary page, or set `siblings` and `boundaries`. |
| `ariaLabels` | Navigation, first, previous, next, last and page-group names; page-name and range builders (one-based). |
| `className`, `pt` | Style the root or parts. |
| `paginatorPages` | Helper computing the numbered window: page items and start or end gaps. |

### Shared types, parts and provider

| Name | What it does and when to use it |
| --- | --- |
| `DataTableSort`, `DataTableSortDirection` | Controlled sort: field plus Ascending or Descending. |
| `DataTableSelectionChangeEvent`, `DataTableRowClickEvent` | New row or `null`, with the triggering event unless from a refresh; activated row and loaded-page index. |
| Table, paginator and column-filter parts | Style or label one element through `pt`, `tablePt`, `paginatorPt` or `filterPt`; every part name is in [parts-and-messages.md](references/parts-and-messages.md). |
| Provider `dataTable`, `paginator`, `columnFilter` messages and icons | Product-wide texts and sort and paging glyphs; every key is in the same reference. |

Set product-wide texts once on the provider (see `cratis-components-theme-application` where installed). Other types: see Types in your language reference.

## Limits and alternatives

- **Narrow screens:** use a query table with cards, or move details to a dialog or route.
- **Grouped actions:** the toolbar is flat; open a dialog from an action instead.
- **Server-driven `DataTableCore`:** control `sort`, `filters` and `globalFilter`, send them with your own query, and set `rowProcessing` to None (see Server-driven DataTableCore in your language reference).
- **Custom matchers** apply to loaded rows only; in server mode map the filter intent to query arguments.

## Verify

- With many rows the paginator stays at the bottom.
- Selecting a row enables row actions and shows details; after it changes or is removed on the server, the details show the fresh row or close.
- In server mode, a search finds a row that starts beyond the first page; changing a filter returns to page one and shrinks the total.
- Without server mode, the screen does not claim whole-collection search.
- The table has an accessible name and the shell has a single main landmark.
