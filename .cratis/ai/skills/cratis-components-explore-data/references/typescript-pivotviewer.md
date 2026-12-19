<!-- cratis-ai-managed: skills/cratis-components-explore-data/references/typescript-pivotviewer.md -->
# PivotViewer in TypeScript

Import from `@cratis/components/PivotViewer`. Exports: `PivotViewer`, `getPropertyPath`, `getValueByPath`, and the types `PivotViewerProps<TItem>`, `PivotDimension<TItem>`, `PivotFilter<TItem>`, `PivotFilterOption`, `PivotGroup<TItem>`, `PivotPrimitive`, `PivotPropertyValue`, `PropertyAccessor<TItem>`, `PivotViewerLabels`, `PivotViewerColors`. Names in examples are illustrative.

## Signatures

- `PivotPrimitive` is `string | number | boolean | Date | null | undefined`; every `getValue` returns one.
- `cardRenderer: (item) => { title: string; labels?: string[]; values?: string[] }`. Format numbers and dates into these strings yourself.
- `detailRenderer: (item, onClose) => ReactNode`, called as a plain function: return a component element (keyed by item identity) when the content needs hooks. `item` is the object that was clicked, even after `data` is replaced; look the current item up by its id for fresh values.
- `getItemId: (item, index) => string | number`. Derive it from the item (`sensor => sensor.serialNumber`). To relocate a selection among replacement objects the viewer calls it for the stale object with index `0`, so an index-based extractor matches the wrong item. Without it, a text or numeric `id` property is used; items with neither cannot be relocated.
- `searchFields: PropertyAccessor<TItem>[]`, each `(item) => value` written as plain property access (`station => station.address.city`).
- `getPropertyPath(accessor)` returns the dotted path read from an accessor, or an empty string; `getValueByPath(item, path)` reads it.
- `PivotDimension`: `key`, `label`, `getValue`, `formatValue?: (value: PivotPrimitive) => string`, `sort?: (a: PivotGroup, b: PivotGroup) => number`. `formatValue` sets only the `label` that `sort` receives; axis labels show `String(value)`.
- `PivotGroup`: `key`, `label`, `value`, `items`, `count`.
- `PivotFilter`: `key`, `label`, `getValue`, `type?: 'string' | 'number' | 'date' | 'custom'`, `multi?`, `options?: PivotFilterOption[]`, `sort?: (a, b) => number` over options, `buckets?`, `renderEditor?: ({ value, onChange }) => ReactNode`.
- `PivotFilterOption`: `key`, `label`, `value`, `count`; `key` must equal `String(value)`.
- `labels: PivotViewerLabels`, every entry optional; `searchGroup(groupLabel)`, `zoom(percent)` and `itemCount(count)` are functions, the rest strings.
- `colors: Partial<PivotViewerColors>`, CSS color strings for `primaryColor`, `primaryColorText`, `primary500`, `surfaceGround`, `surfaceCard`, `surfaceSection`, `surfaceOverlay`, `surfaceBorder`, `textColor`, `textColorSecondary`, `highlightBg`, `maskbg`, `focusRing`.
- `emptyContent: ReactNode`; `isLoading: boolean`; `loadingLabel` wins over `labels.loading`.

## Filters in this binding

- `type: 'number'` builds a histogram range from the loaded values. `type: 'date'` gives a plain option list with no range; option filters narrow only text and boolean values, so give date facets text values (`occurred.slice(0, 7)`).
- Custom mode: `type: 'custom'` with `renderEditor`, or any filter with `renderEditor`. The editor receives `value: undefined` and an `onChange` the viewer discards; the group shows no active state or clear button. Keep the editor's state in the host, render its own clear control, and pass a narrowed `data` array.
- Pre-counted histogram buckets are not available here; for server-side counts use a standalone FilterPanel beside the view.
- `defaultDimensionKey` that matches no dimension falls back to the first dimension.
- `className` lands on the `.pivot-viewer` root, which fills its parent (`flex: 1`, `max-height: 100%`).
