<!-- cratis-ai-managed: skills/cratis-components-explore-data/references/typescript-filter.md -->
# FilterPanel and filter parts in TypeScript

Import from `@cratis/components/Filter`. Exports: `FilterPanel`, `FilterEditor`, `CheckboxListFilter`, `RangeHistogramFilter`, `useFilterState`, `buildHistogram`, and the types `FilterPanelProps`, `FilterEditorSlotProps`, `FilterEditorProps`, `CheckboxListFilterProps`, `RangeHistogramFilterProps`, `UseFilterStateResult`, `FilterDefinition`, `FilterOption`, `FilterValue`, `HistogramBucket`, `FilterValues`, `RangeValues`, `CustomFilterValues`. Names in examples are illustrative.

## Types

- `FilterValue`: `string | number | boolean | Date | null | undefined`.
- `FilterOption`: `{ key: string; label: string; value: FilterValue; count?: number }`. Selections store `key`, not `value`.
- `HistogramBucket`: `{ start: number; end: number; count: number }`.
- `FilterDefinition`: `key`, `label`, `type?: 'string' | 'number' | 'date' | 'custom'`, `multi?`, `options?`, `numericRange?: { min; max; values?: FilterValue[]; histogram?: HistogramBucket[] }`, `buckets?`, `searchable?`, `searchPlaceholder?`, `searchAriaLabel?`, `autoFocus?`.
- `FilterValues`: `Record<string, Set<string>>`; `RangeValues`: `Record<string, [number, number] | null>`; `CustomFilterValues`: `Record<string, unknown>`.

## FilterPanel

- Required: `isOpen`, `filters`, `filterValues`, `rangeValues`, `anchorRef: RefObject<HTMLButtonElement | null>`, `onClose()`, `onFilterToggle(filterKey, optionKey, multi)`, `onFilterClear(filterKey)`, `onRangeChange(filterKey, range | null)`, `onExpandedFilterChange(key | null)`.
- `expandedFilterKey?: string | null`: the open group; omitted means none open. Store what `onExpandedFilterChange` reports and pass it back, or no group opens.
- Custom editors: `customValues`, `onCustomValueChange(filterKey, value)`, and `FilterEditor` children.
- Panel search: `search`, `onSearchChange(text)` (shows the box), `searchPlaceholder` (also the fallback for group searches), `searchAriaLabel`.
- Names: `aria-label`, `clearFilterAriaLabel`, `clearRangeAriaLabel`. The provider's `messages.filter.label` and `messages.filter.searchAriaLabel` apply when these props are absent.
- Date range groups: `type: 'date'` with `numericRange` bounds in milliseconds; selections stay numbers, so convert them with `new Date(ms)`.
- A group with a matching `FilterEditor` child renders the editor even without `type: 'custom'`.
- Clearing calls `onFilterClear(key)` for options, `onRangeChange(key, null)` for ranges and `onCustomValueChange(key, undefined)` for custom values; own state must implement the same resets.

## FilterEditor

`<FilterEditor filterKey="minimumBattery">{({ value, onChange }) => …}</FilterEditor>` renders nothing itself; the panel places the render function in the group whose `key` equals `filterKey`. `value` is `unknown`; narrow it. `onChange(undefined)` unsets the value and hides the clear button.

## useFilterState

`useFilterState(filters)` returns `filterValues`, `rangeValues`, `customValues`, `expandedFilterKey`, `setExpandedFilterKey`, `handleToggleFilter`, `handleClearFilter`, `handleRangeChange`, `handleCustomValueChange`. Map them by name (see FilterPanel in [typescript.md](typescript.md)). Panel visibility and search text are not included.

## CheckboxListFilter

- Required: `options: FilterOption[]`, `selected: Set<string>`, `onToggle(optionKey)`.
- Optional: `multi` (checkboxes), `searchable` (`true` always, `false` never, omitted when the list overflows), `searchPlaceholder`, `searchAriaLabel`, `autoFocusSearch`, `emptyMessage`, `noMatchesMessage`, `name` (radio group name; generated when omitted).
- `onToggle` reports one key; the host adds, removes or replaces it in `selected`.

## RangeHistogramFilter

- Required: `min`, `max`, `selectedRange: [number, number] | null`, `onChange(range | null, meta?)`.
- `meta` is the optional `ChangeMeta` from `@cratis/components/types`: `source` (`'user'` for drags, key steps and bar clicks) and `nativeEvent`. A one-argument handler is fine; read `meta` only for immediate interaction handling, such as committing on a user change.
- Bars: `values` (counted in the browser) or `histogram` (pre-counted, wins), `buckets`.
- Text: `formatValue(value: number) => string` for endpoint labels and bar tooltips (use it to show dates from millisecond values), `itemsLabel` (unit after a bar's count), `minimumAriaLabel`, `maximumAriaLabel`.

## buildHistogram

`buildHistogram(values: number[], min, max, bucketCount, provided?: HistogramBucket[])` returns the buckets the range draws, each with an added `maxCount` for bar scaling. Raw values are counted into `bucketCount` equal-width buckets; provided buckets keep their counts.
