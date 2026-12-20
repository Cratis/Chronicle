<!-- cratis-ai-managed: skills/cratis-components-edit-schema-data/references/typescript-configurationeditor.md -->
# Configuration editors in TypeScript

Import from `@cratis/components/ConfigurationEditor`. Every `onChange` receives a proposal; apply it by passing the result back, or ignore it.

- `ConfigurationEditorProvider`: `editors: ConfigurationEditorMap` (component type → renderer), `children`. Write each renderer as `ConfigurationEditorRenderer<TValue, TContext>` so its props are checked, and cast it `as never` when adding it to the map (the map cannot know the value types in advance).
- `ConfigurationEditor<TValue, TContext>`: `componentType: string`, `value: TValue`, `onChange: (proposal: TValue) => void`, `readOnly?`, `context?: TContext`, `fallback?: ReactNode | ((props) => ReactNode)`.
- `ConfigurationEditorRenderProps`: `componentType`, `value`, `onChange`, `readOnly`, `context` (optional).
- `useConfigurationEditor(componentType)` returns the registered renderer or `undefined`.
- `OrderedItemEditor<TItem extends OrderedItem>`: `items`, `fixedItems?`, `capabilities: OrderedItemCapabilities`, `onChange: (proposal: OrderedItemProposal<TItem>) => void`, `destinations?: ConfigurationDestination[]`, `createItem?: () => TItem`, `iconCatalog?`, `allowedIcons?`, `iconPickerLabels?`, `isIconAvailable?: (icon) => boolean`, `renderIconField?: (props: OrderedItemIconFieldProps) => ReactNode`, `validate?: (item, items) => OrderedItemValidation | undefined`, `validation?: Record<itemId, OrderedItemValidation>`, `labels?`, `'aria-label'`, `'aria-labelledby'`, `className`, `pt`.
- `OrderedItemCapabilities`: `add`, `remove`, `reorder` (booleans), `fields: { label?, icon?, destination? }` each `'editable' | 'readonly' | 'hidden'`, `maxItems?`, `reasons?` keyed by operation (`add`, `remove`, `reorder`) or field.
- `OrderedItemProposal`: `kind: 'add' | 'remove'` with `item`, `index`; `'move'` with `item`, `fromIndex`, `toIndex`; `'update'` with `item`, `previous`, `field`; all carry `items`.
- `OrderedItemIconFieldProps`: `item`, `value`, `onChange(icon)`, `readOnly`, `invalid`, `validationMessage`, `'aria-label'` (field name including the item) and `'aria-describedby'` (id of the element holding the validation message). Spread both aria attributes onto your chooser so it is named and its message announced.
- `OrderedItemEditor` `pt` parts: `root`, `section`, `sectionTitle`, `list`, `item`, `handle`, `moveUp`, `moveDown`, `label`, `icon`, `destination`, `remove`, `add`, `message`, `state`, `empty`, `status`.
- `PropertyControls`: `groups: PropertyGroup[]`, `values: Record<string, unknown>`, `onChange: (proposal: PropertyChangeProposal) => void` (`name`, `value`, `previous`, `values`), `validate?: (name, value, values) => string | undefined`, `messages?: Record<name, string>`, `readOnly?`, `labels?`, `'aria-label'`, `'aria-labelledby'`, `className`, `pt`.
- `PropertyGroup`: `id`, `title`, `description?`, `properties: PropertyDescriptor[]`.
- Descriptors share `name`, `label`, `description?`, `editable?`, `unavailableReason?`; `kind: 'text'` (`placeholder?`), `'number'` (`min?`, `max?`, `step?`, `unit?`, `required?`), `'boolean'`, `'choice'` (`options: { value, label }[]`).
- `PropertyControls` `pt` parts: `root`, `group`, `groupTitle`, `groupDescription`, `property`, `label`, `value`, `input`, `select`, `unit`, `message`.
- Default labels: `defaultOrderedItemLabels`, `defaultPropertyControlsLabels`; pass only the keys you change.
- `OrderedItemLabels` (all optional): `fixedItems`, `localItems`, `locked`, `empty`, `add`, `maxItemsReached`, `labelField`, `iconField`, `destinationField`, `noDestination`, `noIcon`, `iconUnavailable`, `destinationUnavailable`, `labelRequired`, `untitled`, and formatters `remove(itemLabel)`, `moveUp(itemLabel)`, `moveDown(itemLabel)`, `handle(itemLabel)`, `moved(itemLabel, position, total)`.
- `PropertyControlsLabels` (all optional): `required`, `notANumber`, `belowMinimum(minimum)`, `aboveMaximum(maximum)`, `unset`, `on`, `off`.
- `IconPickerLabels` (for `iconPickerLabels`, all optional): picker texts such as `placeholder`, `title`, `search`, `searchPlaceholder`, `clearSearch`, `close`, `categories`, `library`, `loading`, `empty`, `noResults(query)`, `error`, `notAllowed`, `trigger`.

For examples, see Configuration registry, Ordered items and Property controls in the composition reference.
