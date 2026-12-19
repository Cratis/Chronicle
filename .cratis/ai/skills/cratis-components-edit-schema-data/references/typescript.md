<!-- cratis-ai-managed: skills/cratis-components-edit-schema-data/references/typescript.md -->
# Edit a schema, document or presentation in TypeScript

## Contents

- Package and topic references
- Schema behind Save and Cancel
- Edit one document
- Calendar days that must round-trip
- Avoid
- When it goes off the usual path
- Related skills

## Package and topic references

Components is React-only, so this is the binding whatever the backend SDK. Every editor comes from a subpath of `@cratis/components` and renders under `CratisComponentsProvider` from the package root. Names in the examples are illustrative.

- [typescript-schemaeditor.md](typescript-schemaeditor.md): SchemaEditor props per layout, controlled-mode callbacks, row context, parts, labels and tree helpers.
- [typescript-objectcontenteditor.md](typescript-objectcontenteditor.md) and [typescript-objectnavigationalbar.md](typescript-objectnavigationalbar.md): document editor and breadcrumb bar props.
- [typescript-configurationeditor.md](typescript-configurationeditor.md): registry, OrderedItemEditor and PropertyControls props, proposals, labels and parts.
- [typescript-componentpicker.md](typescript-componentpicker.md): picker hook, picked component, presentation editing and making components pickable.
- [typescript-composition.md](typescript-composition.md): examples for the tree layout, controlled tree, configuration registry, ordered items, property controls, picking and pickable components.

## Schema behind Save and Cancel

Pass the saved schema and the application's save operation. `save` must resolve only after the change is confirmed and reject on failure, because `persist` advances the saved baseline whenever it resolves. If `save` wraps a command that returns a result instead of throwing, check the result (for an Arc command, `isSuccess`) and throw on refusal.

The table flags invalid names and disables Save only for the level on screen, so `persist` first checks the names on every level with the editor's rules; add your own `validatePropertyName` rule to `isValidName` when you pass one. `onChange` records every edit, including the `reset` a Cancel emits, so the draft always matches what the editor shows. An invalid draft is not persisted: the user chooses Edit to fix the listed names, or Discard.

```tsx
import { useState } from 'react';
import { SchemaEditor, type JsonSchema, type JsonSchemaProperty } from '@cratis/components/SchemaEditor';

const isValidName = (name: string) =>
    /^[a-zA-Z_][a-zA-Z0-9_]*$/.test(name) && !['__proto__', 'constructor', 'prototype'].includes(name);

function invalidNames(node: JsonSchema | JsonSchemaProperty, path = ''): string[] {
    const nested = Object.entries(node.properties ?? {}).flatMap(([name, property]) => {
        const at = path ? `${path}.${name}` : name;
        return [...(isValidName(name) ? [] : [at]), ...invalidNames(property, at)];
    });
    return node.items ? [...nested, ...invalidNames(node.items, `${path}[]`)] : nested;
}

export function SchemaDraft({ initial, save }: { initial: JsonSchema; save: (schema: JsonSchema) => Promise<void> }) {
    const [saved, setSaved] = useState(initial);
    const [draft, setDraft] = useState(initial);
    const [saving, setSaving] = useState(false);
    const [failed, setFailed] = useState(false);
    const [invalid, setInvalid] = useState<string[]>([]);
    async function persist() {
        const problems = invalidNames(draft);
        setInvalid(problems);
        if (problems.length > 0) return;
        setSaving(true);
        setFailed(false);
        try {
            await save(draft);
            setSaved(draft);
        } catch { setFailed(true); }
        finally { setSaving(false); }
    }
    function discard() {
        setSaved({ ...saved });
        setDraft(saved);
        setFailed(false);
        setInvalid([]);
    }
    return <><SchemaEditor canEdit={!saving && !failed} schema={saved} onChange={setDraft} onSave={persist} />
        {invalid.length > 0 && <p role="alert">Rename {invalid.join(', ')}, then save again.</p>}
        {failed && <p role="alert">Save failed.</p>}
        {(failed || invalid.length > 0) && <div>
            {failed && <button type="button" onClick={persist}>Retry save</button>}
            <button type="button" onClick={discard}>Discard</button>
        </div>}</>;
}
```

## Edit one document

Use `ObjectContentEditor` to edit one document's values without changing its shape. Keep the authoritative schema fixed. `ObjectContentEditor` reports a missing top-level optional field as an error if that field is included in its editor schema. For a surface that edits only existing optional values, omit absent optional fields from the editor schema, not from the authoritative validator. Here `displayName` is optional and a document without it can still be saved.

```tsx
import { useState } from 'react';
import type { Json, JsonSchema } from '@cratis/components/SchemaEditor';
import { ObjectContentEditor } from '@cratis/components/ObjectContentEditor';

const operatorSchema: JsonSchema = {
    type: 'object', required: ['name'],
    properties: { name: { type: 'string' }, displayName: { type: 'string' } },
};

const editorSchema: JsonSchema = {
    type: 'object', properties: { name: { type: 'string' } },
};

export function OperatorDocument({ validate, save }: { validate: (doc: Json, schema: JsonSchema) => boolean; save: (doc: Json) => void }) {
    const [operator, setOperator] = useState<Json>({ name: 'Aster' });
    const [hasErrors, setHasErrors] = useState(false);
    const canSave = !hasErrors && validate(operator, operatorSchema);
    return <><ObjectContentEditor object={operator} schema={editorSchema} editMode
        onChange={setOperator} onValidationChange={setHasErrors} />
        <button type="button" disabled={!canSave} onClick={() => save(operator)}>Save</button></>;
}
```

## Calendar days that must round-trip

`ObjectContentEditor` reads a `date` value as UTC midnight and stores the picked local midnight as its UTC date, so away from UTC the day can shift by one. When the stored day must be exactly the day the user picked, leave that field out of the editor schema and edit it with `DatePickerInput` from `@cratis/components/Common`, converting through local date parts:

```tsx
import { DatePickerInput } from '@cratis/components/Common';

const toDay = (date: Date) =>
    `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;

const fromDay = (day: string) => {
    const [year, month, dayOfMonth] = day.split('-').map(Number);
    return new Date(year, month - 1, dayOfMonth);
};

export function DeliveryDay({ day, onChange }: { day: string | null; onChange: (day: string | null) => void }) {
    return <DatePickerInput aria-label='Delivery day' value={day ? fromDay(day) : null}
        onChange={(date) => onChange(date ? toDay(date) : null)} />;
}
```

## Avoid

- Don't change the schema when editing a document value. `onChange` on `ObjectContentEditor` returns the changed document.
- Don't treat a draft edit as a save. Persist only when the caller's `save` operation runs.

## When it goes off the usual path

- **A name is rejected or Save stays disabled:** an invalid name at the level on screen is marked invalid and keeps Save disabled until it is corrected; a schema the editor cannot represent shows an alert and disables Edit and Save until a valid `schema` is supplied. For a name, check that it matches `^[a-zA-Z_][a-zA-Z0-9_]*$`, is not `__proto__`, `constructor` or `prototype`, and is unique among siblings.
- **An invalid nested name reaches Save:** returning to a parent level re-enables Save even if a nested name is invalid. Keep the whole-draft check in `persist`; verify by entering `2nd` as a nested name, returning to the root and saving: nothing is written and the name is listed.
- **Save fails:** the table exits edit mode without awaiting `onSave`. Keep the draft for retry and advance `schema` only after persistence succeeds. Verify by saving, editing again and cancelling: the saved change remains without another write. Then make the command refuse: the draft stays unsaved, Edit is blocked, and Retry and Discard appear.
- **An external schema uses richer keywords or shapes:** check that they fit the editor's JSON Schema subset before editing; for example, the editor cannot edit tuple-valued `items`. Validate the saved result with the application's authoritative validator when external constraints matter.

## Related skills

- `cratis-components-submit-form` — bind a known command's fields instead of editing a schema.
