<!-- cratis-ai-managed: skills/cratis-components-edit-schema-data/references/typescript-schemaeditor.md -->
# SchemaEditor in TypeScript

## Contents

- Imports
- Props for both layouts
- Table layout props
- Tree layout props
- Row context, row state and parts
- Labels
- Tree helpers
- Glyph components

## Imports

Import everything from `@cratis/components/SchemaEditor`: `SchemaEditor`, `defaultSchemaEditorLabels`, `PropertyConceptsProvider`, `usePropertyConcepts`, `PropertyType`, `PropertyNameProblem`, `PropertyTypeGlyph`, `GlyphMenu`, the tree helpers below, `DEFAULT_TYPE_FORMATS`, and the types `JsonSchema`, `JsonSchemaProperty`, `Json`, `TypeFormat`, `Property`, `PropertyConcept`, `SchemaEditorProps`, `SchemaEditorLabels`, `SchemaEditorLayout`, `SchemaEditorParts`, `SchemaPropertyContext`, `SchemaPropertyRowState`, `GlyphMenuProps`, `GlyphMenuItem`, `PropertyConceptsProviderProps`. `ChangeMeta` comes from `@cratis/components/types`.

## Props for both layouts

- `layout?: 'table' | 'tree'`.
- `schema?: JsonSchema`.
- `onChange?: (schema: JsonSchema, meta?: ChangeMeta) => void` — the editor sets `meta.source` to `'user'` or `'reset'`.
- `allowRequired?: boolean`; `allowKeyProperty?: boolean | ((property: Property, context: SchemaPropertyContext) => boolean)`.
- `isPropertyProtected?: (property: Property) => boolean`.
- `validatePropertyName?: (name: string, property: Property, siblings: Property[]) => string | undefined` — return a message to reject.
- `onPropertyRenamed?: (property: Property, previousName: string) => void`; `onPropertyRemoved?: (property: Property) => void`.
- `header?: ReactNode`; `footer?: ReactNode`; `labels?: Partial<SchemaEditorLabels>`; `className?: string`.

## Table layout props

- `editMode?: boolean`, `canEdit?: boolean`, `canNotEditReason?: string`.
- `onSave?: () => void`, `onCancel?: () => void`, `saveDisabled?: boolean`, `cancelDisabled?: boolean`.
- `eventTypeName?: string`, `typeFormats?: TypeFormat[]` (`{ jsonType, format }`).

The table ignores `concepts`, controlled mode, row slots, selection, `pt` and `readOnly`.

## Tree layout props

- Owned mode: `schema`, `onChange`, `onPropertiesChange?: (properties: Property[]) => void`.
- Controlled mode: `properties?: Property[]` plus the edit callbacks, each applied with the helper of the same shape:
  - `onAddProperty?: (type: PropertyType, concept?: string) => void`
  - `onAddChildProperty?: (parentId: string, type: PropertyType, concept?: string) => void`
  - `onDeleteProperty?: (propertyId: string) => void`
  - `onRenameProperty?: (propertyId: string, name: string) => void` — the name is already checked
  - `onChangePropertyType?: (propertyId: string, type: PropertyType, concept?: string) => void`
  - `onSetKeyProperty?: (propertyId: string) => void` — sets or clears the key
  - `onSetRequiredProperty?: (propertyId: string, isRequired: boolean) => void`
  - `onSetGeneratedProperty?: (propertyId: string, isGenerated: boolean) => void`
- `allowGeneratedProperty?: boolean | ((property, context) => boolean)`.
- `concepts?: PropertyConcept[]` (`{ name, type }`), `readOnly?: boolean`.
- `selectedPropertyId?: string | null`, `onPropertyClick?: (propertyId: string) => void`.
- `renderPropertyLeading`, `renderPropertyAccessory`, `renderPropertyDetails`: `(property, context) => ReactNode`.
- `renderPropertyTypeBadge?: (property, context, defaultBadge: ReactNode) => ReactNode`.
- `getPropertyRowState?: (property, context) => SchemaPropertyRowState | undefined`.
- `'aria-label'`, `'aria-labelledby'`, `pt?: SchemaEditorParts`.

## Row context, row state and parts

- `SchemaPropertyContext`: `depth` (0 = root), `siblings`, `properties` (the whole tree), `readOnly`.
- `SchemaPropertyRowState`: `className`, `attributes` (`data-*` keys only), `title`, `lockType`, `lockTypeReason`.
- `pt` parts: `root`, `header`, `list`, `property`, `row`, `leading`, `name`, `nameInput`, `badge`, `typeButton`, `menu`, `menuItem`, `required`, `key`, `generated`, `accessory`, `remove`, `protected`, `details`, `add`, `empty`, `message`, `footer`.
- Mark a control inside a row slot with `data-schema-row-select` when clicking it should still select the row.

## Labels

`SchemaEditorLabels` requires `edit`, `save`, `cancel`, `addProperty`, `actions`, `navigateBack`, `emptyMessage`, `navigateToItemDefinition`, `navigateToProperties`, `propertyName`, `propertyType`, `arrayItemType`, `deleteProperty`, `invalidJson`. The optional keys, mostly for the tree, are strings or formatters taking the property name:

- Structure and rows: `schema`, `addPropertyTo(name)`, `nestedProperties(name)`, `propertyNameFor(name)`, `renameHint`, `deletePropertyFor(name)`, `changeType(name, typeName)`, `propertyTypes`, `concepts`, `noConcepts`.
- Toggles: `required`, `requiredProperty(name)`, `requiredHelp`, `keyProperty(name)`, `setAsKey`, `isKey`, `generatedProperty(name)`, `setAsGenerated`, `isGenerated`, `keyColumn`, `requiredColumn`, `protectedProperty`.
- Name problems: `nameRequired`, `nameReserved(name)`, `nameDuplicate(name)`.
- Type names: `typeString`, `typeNumber`, `typeBoolean`, `typeDate`, `typeTime`, `typeUniqueIdentifier`, `typeStringArray`, `typeNumberArray`, `typeObject`, `typeObjectArray`.

Pass only the keys you change. The table honors the required keys plus `keyColumn`, `requiredColumn`, `requiredProperty`, `keyProperty` and `protectedProperty`.

## Tree helpers

All pure; each returns a new `Property[]`.

- `jsonSchemaToProperties(schema)`, `propertiesToJsonSchema(properties, base?)`.
- `addProperty(properties, type, existingCount, concept?)`, `addChildProperty(properties, parentId, type, existingCount, concept?)` — without a concept the new name is `property` or `nested` followed by `existingCount + 1`, not checked against siblings; pass a count whose name is free at that level (see Controlled tree in the composition reference), never a plain `totalPropertyCount`, which can repeat a sibling's name after a delete.
- `removeProperty(properties, id)`, `renameProperty(properties, id, name)`, `changePropertyType(properties, id, type, concept?)`.
- `setKeyProperty(properties, id)`, `setRequiredProperty(properties, id, isRequired)`, `toggleRequiredProperty(properties, id)`, `setGeneratedProperty(properties, id, isGenerated)`.
- Queries: `findPropertyById`, `findPropertyByName`, `findSiblingProperties(properties, id)`, `totalPropertyCount`.
- Naming: `findPropertyNameProblem(name, propertyId, siblings)`, `uniquePropertyName(siblings, candidate)`, `conceptPropertyName(concept)`.

## Glyph components

- `PropertyTypeGlyph`: `type: PropertyType` — the colored glyph the editor shows for that type.
- `GlyphMenu<TKey extends string | number>`: `items: readonly GlyphMenuItem<TKey>[]` (`key`, `label`, `glyph: PropertyType`), `value: TKey`, `onChange: (key: TKey) => void`, `label: string` (accessible name of menu and trigger), `name?` (stable name for tests and the picker), `disabled?`. It stacks above the nearest dialog.
