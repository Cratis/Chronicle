---
name: cratis-components-edit-schema-data
description: Use when users edit a runtime JSON Schema (SchemaEditor, table or tree layout), the values of one schema-described document (ObjectContentEditor), a component's configuration (ConfigurationEditor, OrderedItemEditor, PropertyControls), or the presentation of a rendered component (ComponentPicker). Not for command input with known fields (use cratis-components-submit-form), lists (cratis-components-display-list) or pivoting and time travel over data (cratis-components-explore-data).
compatibility: Requires react and @cratis/components.
---
<!-- cratis-ai-managed: skills/cratis-components-edit-schema-data/SKILL.md -->

# Edit a schema, document or presentation

## Contents

- What these editors are
- When to use which
- How they behave at runtime
- Default path
- Capability catalog
- Pitfalls

## What these editors are

Cratis Components ships four families of structural editors. Each one shows data the host passes in and reports changes; none of them saves anything:

- **SchemaEditor** edits a JSON Schema's properties: names, types, formats, nesting, required, key and generated markers, in a table layout (drill-in, Edit/Save/Cancel) or a tree layout (inline, live).
- **ObjectContentEditor** shows one JSON document against its schema and, in edit mode, edits its top-level scalar values. **ObjectNavigationalBar** is its breadcrumb bar, reusable for any tree-like browser.
- **Configuration editors**: a registry (`ConfigurationEditorProvider`, `ConfigurationEditor`) picks an editor per component type; `OrderedItemEditor` edits an ordered list such as navigation entries; `PropertyControls` renders generic controls from descriptors.
- **ComponentPicker** lets a user point at a rendered component; `PresentationPropertyEditor` proposes changes to its declared presentation properties.

Set up `CratisComponentsProvider` and the Components stylesheet (aggregate or per-area) first; `cratis-components-theme-application` owns that setup. Names in examples (`OrderPlaced`, `navigation`) are illustrative.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed. Components is React-only: its code is in the typescript reference.

## When to use which

| Need | Use |
| --- | --- |
| Design or change a schema behind a Save/Cancel form | SchemaEditor, table layout (default) |
| Schema edits apply live, nested properties shown inline, row slots, concepts | SchemaEditor, tree layout |
| Host applies every schema edit itself (side effects, mappings) | Tree layout in controlled mode |
| Inspect or correct one stored document | ObjectContentEditor |
| Breadcrumbs for your own nested browser | ObjectNavigationalBar |
| Per-component settings panel | ConfigurationEditorProvider + ConfigurationEditor |
| Ordered entries with label, icon, destination | OrderedItemEditor |
| Generic text/number/boolean/choice settings | PropertyControls |
| "Which part of the screen?" for feedback, inspector or presentation edits | ComponentPicker (+ PresentationPropertyEditor) |

## How they behave at runtime

**Table layout.** Read-only until the user chooses Edit; `editMode` only sets the initial mode. Edit snapshots the draft as the cancellation baseline. Each structural change emits the whole draft schema through `onChange` with source `user`. Save is disabled while a name *at the level shown* is invalid or the schema is malformed; it calls `onSave()` with no data, leaves edit mode and does not await anything. Cancel restores the baseline, emits it through `onChange` with source `reset` only if the draft differed, then calls `onCancel()`. A new valid `schema` input replaces draft *and* baseline, even mid-edit, so feeding every `onChange` back as `schema` breaks discard. A malformed schema shows an alert and disables Edit, Save and Add until a valid one arrives.

Table names must be identifiers (`^[a-zA-Z_][a-zA-Z0-9_]*$`), unique among siblings and not prototype keys, then pass `validatePropertyName`. A duplicate is refused; any other invalid name is written into the draft and flagged, but only for the level on screen: leave a nested object with an invalid name and Save enables again, so check every level of the draft before persisting it. Delete has no confirmation and there is no undo. [Editing rules](references/editing-rules.md) has the exact naming, retyping, keyboard and selection rules of both layouts and the picker.

**Tree layout.** No Save or Cancel: every edit is live. In *owned* mode it converts `schema`, keeps the property tree, and emits the complete schema after each edit; passing back the emitted or the same schema changes nothing, a different one rebuilds the tree with new property ids. In *controlled* mode (`properties` given) it changes nothing itself and offers an edit only if its callback is supplied; toggle callbacks imply their allow flag unless that flag is explicitly `false`; `onChange`, `onPropertiesChange`, `onPropertyRemoved`, `onPropertyRenamed` fire only in owned mode. New properties are `property<n>` / `nested<n>`, with n one more than the number of properties in the whole tree, unchecked against siblings: after a delete, Add can repeat a sibling's name, and the written schema keeps one property per name, so the new one replaces the old. In owned mode, rename the new property at once; in controlled mode, pass a count whose default name is unused (the typescript reference shows how).

**Schema mapping.** Both layouts edit a subset: `properties`, `required`, `items`, `type`, `format`, `x-key` (one per object), `x-generated` and `x-concept` (tree). No `null`, boolean schemas, unions or tuples; `$ref` and `definitions` are not resolved, so pass shapes inline. The tree's unique identifier reads format `uuid` or `guid` and writes `uuid`; the table offers `guid`. Unmodelled keywords (`enum`, `oneOf`, …) are kept on unchanged properties and can be dropped on retype; [schema mapping](references/schema-mapping.md) has the rules per layout. Markers are annotations only: `x-key` does not check uniqueness, `x-generated` generates nothing, `required` means present (an empty string passes), a nested required does not require its parent. Changing a type never migrates stored data. Formats such as `guid` or `int64` are conventions your validator must understand.

**ObjectContentEditor.** Read-only by default. Nested objects and arrays open via its breadcrumbs, but only top-level properties get inputs in edit mode; object and array fields show a "not yet supported" text. Inputs: checkbox for boolean, number input for number/integer, date picker for `date`, date-time picker for `date-time` (ISO string), textarea for strings over 50 characters, text otherwise. A `date` is read as UTC midnight and shown in local time, and the picked local midnight is stored as its UTC `YYYY-MM-DD`: away from UTC the day can shift by one, so edit days that must round-trip in your own date-only form using local date parts. It keeps no copy of the value: each edit emits the whole updated object, which the host must pass back. Validation runs only in edit mode at the root: every schema property is treated as required (regardless of `required`), numbers must parse, `email` is pattern-checked and `uri` must start with `http://` or `https://`; `onValidationChange(hasErrors)` reports it.

**Configuration editors** are proposal-based: `onChange` receives the value or collection that *would* result; the host applies it by passing it back, or ignores it to cancel. `ConfigurationEditor` renders the registered editor or `fallback`, else nothing, has no root element, and forwards `readOnly` and `context` without enforcing them. The registry has no built-in types; nested providers add to and override their parent.

**ComponentPicker** finds components by `data-cratis-component` (optional `data-cratis-component-id`, part via `data-cratis-part`); an unmarked element resolves to its nearest marked ancestor. While active, hover outlines and names a component, click or Enter confirms (the click is swallowed), Escape cancels and arrow keys walk the component tree; the overlay never takes focus. Presentation values come from an in-memory registry, not the DOM.

## Default path

The usual case is a schema editor in a Save/Cancel form:

1. Load the saved schema and keep it as the *saved* value, separate from a *draft* the host tracks.
2. Render SchemaEditor (table layout) with the saved schema, a root name in `eventTypeName` (for example `OrderPlaced`), and `allowRequired` / `allowKeyProperty` as the domain needs.
3. Record every `onChange` value as the draft, including Cancel's `reset`; do not feed it back as `schema`.
4. In `onSave`, first check the names at every level of the draft (the editor guards only the level on screen); if one fails, show it and do not persist; the user can Edit to fix it or Discard. Otherwise persist the draft through a command and show pending state. The editor has already left edit mode showing the draft. On success, make the draft the saved value. On failure, block Edit with `canEdit` (a new Edit would snapshot the unsaved draft as its baseline) and offer Retry, or Discard by passing a fresh copy of the saved schema, which resets the editor.
5. Validate the saved schema at the server; the editor checks structure and names only.

The typescript reference shows this form, the whole-draft name check and a date-only form; its per-component sections cover props, parts, labels, helpers and worked examples.

## Capability catalog

### SchemaEditor — both layouts

- `layout` — `table` (default) or `tree`.
- `schema` — the schema to show; required unless the tree is controlled through `properties`.
- `onChange(schema, meta)` — whole schema after a change; `meta.source` tells user edits from `reset`.
- `allowRequired` — offer the required toggle (table: Required column).
- `allowKeyProperty` — offer the key toggle (`x-key`); a predicate decides per property in the tree; in the table a predicate enables the column for every row.
- `isPropertyProtected(property)` — properties that can be neither renamed nor removed.
- `validatePropertyName(name, property, siblings)` — extra name rule after built-ins; return a message to reject.
- `onPropertyRenamed(property, previousName)`, `onPropertyRemoved(property)` — after the edit is applied; use to update references by name.
- `header`, `footer` — host content above and below (tree: footer sits beside Add).
- `labels` — override only the keys you change (action, name, type, toggle, name-problem and type-name texts; some format the property name); `defaultSchemaEditorLabels` holds the English defaults; the table's Property and Type headers and its name messages stay English.
- `className` — extra root class.

### SchemaEditor — table layout only

- `editMode` — initial mode (not controlled).
- `canEdit` — `false` makes Edit inert; `canNotEditReason` renders it disabled with a tooltip.
- `onSave()`, `onCancel()` — workflow callbacks; carry no data.
- `saveDisabled`, `cancelDisabled` — hide those actions.
- `eventTypeName` — root breadcrumb text.
- `typeFormats` — replace the leaf type/format list (`jsonType` + `format`; defaults in `DEFAULT_TYPE_FORMATS`, listed in schema mapping); `object` and `array` always remain.

### SchemaEditor — tree layout only

- `onPropertiesChange(properties)` — owned mode: the tree after each edit, to follow ids.
- `properties` — controlled mode: the tree to show.
- `onAddProperty`, `onAddChildProperty`, `onDeleteProperty`, `onRenameProperty`, `onChangePropertyType`, `onSetKeyProperty`, `onSetRequiredProperty`, `onSetGeneratedProperty` — controlled-mode edits; an edit without its callback is not offered.
- `allowGeneratedProperty` — offer the Generated toggle (`x-generated`); boolean or predicate.
- `concepts` — concept list offered as types; overrides `PropertyConceptsProvider`; an empty list shows a disabled hint.
- `readOnly` — show the tree without any edit.
- `selectedPropertyId`, `onPropertyClick(id)` — host-owned row selection.
- `renderPropertyLeading`, `renderPropertyAccessory`, `renderPropertyDetails` — per-row slots (start, end, under the row).
- `renderPropertyTypeBadge(property, context, defaultBadge)` — replace or wrap the type badge.
- `getPropertyRowState(property, context)` — row `className`, `data-*` attributes, `title`, `lockType`, `lockTypeReason`.
- `aria-label`, `aria-labelledby` — accessible name (default: the schema label).
- `pt` — extra attributes (class, style, `data-*`) per stable part; part names are in your language reference.
- Row context: `depth` (0 = root), `siblings`, `properties`, `readOnly`.

### Concepts, model and helpers

- `PropertyConceptsProvider` (`concepts`) — concepts for every tree editor inside; `usePropertyConcepts()` reads them (empty without a provider).
- `PropertyConcept` — `name` + underlying `type`.
- `PropertyType` — string, number, boolean, date, time, uniqueIdentifier, object, stringArray, numberArray, objectArray.
- `Property` — `id`, `name`, `type`, `concept`, `children`, `isKey`, `isGenerated`, `isRequired`, plus preserved `vendorKeywords`, `itemVendorKeywords`, `schemaKeywords`, `itemSchemaKeywords`.
- `jsonSchemaToProperties(schema)` — schema to tree, fresh ids.
- `propertiesToJsonSchema(properties, base)` — tree to schema; keeps `base` root keys except type, properties and required.
- `addProperty(properties, type, existingCount, concept)`, `addChildProperty(properties, parentId, type, existingCount, concept)` — append; the name is `property`/`nested` + (`existingCount` + 1), unchecked, so pass a count whose name is unused.
- `removeProperty`, `renameProperty`, `changePropertyType`, `setKeyProperty`, `setRequiredProperty`, `toggleRequiredProperty`, `setGeneratedProperty` — pure edits for controlled mode.
- `findPropertyById`, `findPropertyByName`, `findSiblingProperties`, `totalPropertyCount` — tree queries.
- `findPropertyNameProblem(name, propertyId, siblings)` → `PropertyNameProblem` (`empty`, `reserved`, `duplicate`) or nothing; `uniquePropertyName(siblings, candidate)`; `conceptPropertyName(concept)`.
- `CONCEPT_KEYWORD`, `KEY_KEYWORD`, `GENERATED_KEYWORD` — `x-concept`, `x-key`, `x-generated`.
- `PropertyTypeGlyph` (`type`) — the editor's colored glyph for a property type, for your own UI.
- `GlyphMenu` — single-choice menu styled like the type menu: `items` (`key`, `label`, `glyph` property type), `value`, `onChange(key)`, `label` (accessible name), `name`, `disabled`.
- Shared types: `JsonSchema`, `JsonSchemaProperty`, `Json`, `TypeFormat`, `ChangeMeta`.

### ObjectContentEditor and ObjectNavigationalBar

- `object`, `schema` — the document and its schema (required).
- `editMode` — render inputs for top-level properties.
- `onChange(object, meta)` — whole updated object; without it edits go nowhere.
- `onValidationChange(hasErrors)` — edit mode only; use to gate Save.
- `timestamp` — shows when the snapshot was captured.
- `className` — extra root class.
- ObjectNavigationalBar: `navigationPath` (host-owned segments, empty = root), `onNavigate(index)` (keep the first `index` segments; 0 = root, back = one up), `backLabel` (the only localizable text), `className`.

### ConfigurationEditor registry

- `ConfigurationEditorProvider` (`editors`: component type name → renderer).
- `ConfigurationEditor` — `componentType`, `value`, `onChange(proposal)`, `readOnly`, `context` (passed through untouched), `fallback` (content, or a renderer with the same props).
- Renderer props: `componentType`, `value`, `onChange`, `readOnly`, `context`.
- `useConfigurationEditor(componentType)` — the registered renderer or nothing.

### OrderedItemEditor

- `items` — `id` (host-assigned, stable), `label`, optional `icon` (`library`, `key`, `variant`) and `destination`; extra fields pass through.
- `fixedItems` — inherited, shown as Locked, never in proposals.
- `capabilities` — `add`, `remove`, `reorder`, `fields` (label/icon/destination → `editable`, `readonly`, `hidden`; omitted = hidden), `maxItems`, `reasons` (shown text).
- `onChange(proposal)` — `kind` `add`/`remove` (`item`, `index`), `move` (`fromIndex`, `toIndex`), `update` (`item`, `previous`, `field`); every proposal carries the resulting `items`.
- `createItem()` — required for adding; focus moves to the new label.
- `validate(item, items)` — messages by field or `item`; only update proposals are validated, and a blank editable label is rejected.
- `validation` — external messages keyed by item id.
- `destinations` — `id`, `label`, `group`; unknown stored ids are flagged.
- `iconCatalog`, `allowedIcons`, `iconPickerLabels`, `isIconAvailable(icon)` — built-in icon picker; `renderIconField(props)` replaces it with your control, which receives `item`, `value`, `onChange(icon)`, `readOnly`, `invalid`, `validationMessage`, `aria-label` and `aria-describedby` (put both aria attributes on your control).
- `labels` (`defaultOrderedItemLabels`: section, field, state, action and move-announcement texts), `pt` (per-part attributes), `aria-label`, `aria-labelledby`, `className`.
- Reorder by move buttons, or Arrow Up/Down or dragging on the handle; moves are announced.

### PropertyControls

- `groups` — `id`, `title`, `description`, `properties` (descriptors).
- Descriptor base: `name` (key in `values`), `label`, `description`, `editable`, `unavailableReason`; kinds `text` (`placeholder`), `number` (`min`, `max`, `step`, `unit`, `required`), `boolean`, `choice` (`options` of value/label).
- `values`, `onChange({ name, value, previous, values })` — numbers are range-checked first; an empty optional number proposes no value (cleared).
- `validate(name, value, values)`, `messages` — own rules and external feedback.
- `readOnly` — show every value as text.
- `labels` (`defaultPropertyControlsLabels`: required, number, unset and on/off texts), `pt` (per-part attributes), `aria-label`, `aria-labelledby`, `className`.

### ComponentPicker

- `useComponentPicker({ resolve })` → `isPicking`, `start()` (resolves the pick or nothing; restarting cancels), `cancel()`, `picker` (render once under `CratisComponentsProvider`).
- `ComponentPicker` — `active`, `onPick`, `onCancel`, `resolve`; for state you drive yourself.
- `resolve(element)` — returns host `context` (screen, feature); empty without it.
- Picked component: `component`, `id`, `part`, `element`, `rect`, `presentationProperties` (`name`, `label`, `type` string/boolean/number/enum, `values`, `description`, `defaultValue`, `value`, `editable`), `ancestors` (nearest first), `context`.
- `describeComponentElement(root, target, resolve)` — describe a marked root (an ancestor or any marked element); `target` reports the part.
- `ComponentHighlight` (`target`, `label`) — passive outline; nothing for no target.
- `data-cratis-picker-ignore` — on a host element (a Stop picking button, a side panel): hover and clicks inside it neither highlight nor pick, and reach the element normally.
- `PresentationPropertyEditor` — `picked`, `onChange(changes)` (`property`, `from`, `to`; empty when nothing differs), `preview` (live temporary overrides), `className`.
- `proposedChanges(picked, draft)`, `previewPresentationChanges(element, changes)` (returns an idempotent revert).
- `describeComponent(name, properties)` + `useComponentPresentation(descriptor, props, id)` — make your own component pickable; render from the returned effective props and put the returned markers on the root.
- `componentMarker(name, id)` — pickable without editable properties.
- `knownComponentDescriptors()`, `registeredComponentFor(element)`, `componentAttribute`, `componentIdAttribute`, `componentInstanceAttribute`.
- Built-in descriptors: most Components controls, dialogs, pages and table column headers are pickable; [editing rules](references/editing-rules.md) lists them.

## Pitfalls

- In controlled tree mode, store the `Property` objects (with their keyword fields) or use the helpers; rebuilding name/type pairs loses keywords and original types.
- Do not persist tree property ids; they change whenever a different schema is loaded, so reference properties by name.
- ObjectContentEditor's checks are not schema validation; validate the full object at the server.
- Configuration and picker proposals are not permissions; check each at the write boundary.
- `preview` and `previewPresentationChanges` change only what is rendered; save accepted changes yourself.
