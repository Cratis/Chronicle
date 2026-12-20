<!-- cratis-ai-managed: skills/cratis-components-choose-control/references/typescript-iconpicker.md -->
# IconPicker in TypeScript

Import from `@cratis/components/IconPicker`. `IconPicker` takes only its listed props and no ref.

- `value: IconPickerValue | null | undefined` and `onChange: (value: IconPickerValue) => void` are required. `IconPickerValue` is `{ library: string; key: string; variant?: string }`. There is no clear action: `onChange` only ever emits a chosen icon.
- `catalog: IconPickerCatalog` is required: `libraries` (`IconPickerLibrary`: `{ id, name, version?, attribution? }`), `icons: IconPickerEntry[]`, `status?: IconPickerCatalogStatus` (`'ready' | 'loading' | 'error'`) and `error?: string`.
- `IconPickerEntry` extends the value with `name`, `categories: readonly string[]` and `renderPreview: () => ReactNode`, plus optional `tags`, `aliases` (extra search terms) and `deprecated`.
- `allowed?: IconPickerAllowed`: a list of values or `(entry) => boolean`; other icons stay listed but cannot be chosen.
- `readOnly`, `disabled`, `invalid` are booleans; `validationMessage?: string` renders under the trigger and marks the field invalid unless `invalid` is passed explicitly (`invalid={false}` keeps it valid while the message shows); `placement?: IconPickerPlacement` (`'bottom start' | 'bottom' | 'bottom end' | 'top start' | 'top' | 'top end' | 'start' | 'end'`); `compactGroupSize?: number`; `id?` (lands on the trigger button, so `<label htmlFor>` works), `className?`, and `aria-label`, `aria-labelledby`, `aria-describedby` strings.
- `pt?: IconPickerParts`, each key taking that element's attributes plus `data-*` (`IconPickerPartAttributes`; `search` omits `value`, `defaultValue`, `onChange` and `type`): `root`, `trigger`, `glyph`, `name`, `message`, `popover`, `dialog`, `title`, `close`, `search`, `clear`, `categories`, `category`, `library`, `summary`, `status`, `group`, `groupTitle`, `showAll`, `grid`, `tile`, `tileIcon`, `tileName`, `provider`, `attribution`.
- `labels?: IconPickerLabels` overrides any of these; `defaultIconPickerLabels` holds the defaults.
  - Strings: `placeholder`, `title`, `search`, `searchPlaceholder`, `clearSearch`, `close`, `categories`, `allCategories`, `uncategorized`, `library`, `allLibraries`, `loading`, `empty`, `clearFilters`, `error`, `deprecated`, `notAllowed`, `trigger` (the field's name when none is given).
  - Functions: `showAll(count)`, `summary(summary: IconPickerSummary)`, `noResults(query)`, `missingSelection(identity)`, `credit(name, version, attribution)`.

## Helpers

- `toIconPickerValue(source)` strips an entry to the value you persist.
- `isSameIconPickerValue(left, right)` compares two values; `iconPickerIdentity(value)` gives an equality key; `formatIconPickerIdentity(value)` gives display text.
- `isIconPickerAllowed(entry, allowed)` applies the `allowed` rule to a catalog entry. To validate a stored value, first find its entry, for example `catalog.icons.find(icon => isSameIconPickerValue(icon, stored))`, then apply the rule; decide yourself what a value with no entry means.
