<!-- cratis-ai-managed: skills/cratis-components-edit-schema-data/references/typescript-objectcontenteditor.md -->
# ObjectContentEditor in TypeScript

Import `ObjectContentEditor` from `@cratis/components/ObjectContentEditor`, the `Json` and `JsonSchema` types from `@cratis/components/SchemaEditor`, and `ChangeMeta` from `@cratis/components/types`.

- `object: Json` — the document; pass back each value from `onChange`.
- `schema: JsonSchema`.
- `editMode?: boolean`.
- `onChange?: (object: Json, meta?: ChangeMeta) => void` — the whole updated document.
- `onValidationChange?: (hasErrors: boolean) => void`.
- `timestamp?: Date`; `className?: string`.

A `format: 'date'` field is read with `new Date(value)` (UTC midnight) and written as the UTC date of the picked local midnight, so away from UTC the day can shift by one. For days that must round-trip, see Calendar days that must round-trip in the main typescript reference.
