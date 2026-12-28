<!-- cratis-ai-managed: skills/cratis-components-edit-schema-data/references/editing-rules.md -->
# Editing rules in detail

## Table layout

- New properties are strings with the first free name of `newProperty`, `newProperty1`, `newProperty2`, …
- A name must match `^[a-zA-Z_][a-zA-Z0-9_]*$`, be unique among its siblings and not be `__proto__`, `constructor` or `prototype`; then `validatePropertyName` runs. A rename to a sibling's name is refused (the old name stays); any other invalid name is written into the draft and flagged on its row. The flags and the Save guard cover only the level on screen, so a host that persists the draft checks every level itself.
- Renaming or deleting keeps the object's `required` list consistent. Delete has no confirmation; there is no undo, batch edit or row selection.
- Retyping normalizes: `array` gets string `items`, `object` gets empty `properties`, a leaf drops nested structure, and a type without a format drops `format` (a nullable property keeps the `?` marker as `format: '?'`). Changing an array's item type replaces `items`.
- Objects and arrays of objects open through breadcrumbs whose root text is `eventTypeName` (blank by default).

## Tree layout

- The type menu offers text, number, boolean, date, time and unique identifier, then concepts, then object and lists of text, numbers or objects. It ignores `typeFormats`; its number type covers both `integer` and `number`.
- New properties are `property<n>` (`nested<n>` for objects and lists of objects), with n one more than the number of properties in the whole tree, and are not checked against siblings: after a delete the name can repeat a sibling's, and the written schema then holds only the new property under that name. A property added with a concept gets a sibling-unique name from the concept with a lower-cased first letter.
- Rename by double-click or F2; Enter commits, Escape cancels. Blank, reserved (`__proto__`, `constructor`, `prototype`) and duplicate names are rejected, then `validatePropertyName` runs; no identifier style is imposed.
- Choosing a primitive type clears the concept. Object types keep their children; other types drop them.
- A row click selects the row. Clicks on buttons, inputs, labels and links inside a row do not select, unless the control or an ancestor inside the row carries `data-schema-row-select`.
- The type menu and `GlyphMenu` stack above the nearest dialog.

## ComponentPicker

- Hover outlines and names the component under the pointer; an unmarked element resolves to its nearest marked ancestor.
- Click or Enter confirms; the confirming click is swallowed so the page does not act on it. Escape cancels; inside a dialog it cancels the pick, not the dialog.
- Arrow Up moves to the parent component, Arrow Down to the first child, Arrow Left and Right to the siblings. Focus changes are followed.
- The overlay never takes focus, announces through a polite live region, and stacks above the topmost dialog, navigating only inside it.
- Hover and clicks inside an element carrying `data-cratis-picker-ignore` are left alone, so host controls there (for example a Stop picking button) keep working while the picker is active.
- Built-in pickable components: Button, IconButton, Badge, Chip, Avatar, Tag, Skeleton, ProgressSpinner, ProgressBar, Surface, NumericInput, NumberInput, ToggleGroup, Checkbox, Switch, Radio, ComboBox, DatePickerInput, GlyphMenu, Tabs, Breadcrumbs, Message, Toolbar parts, TextInput, TextArea, Dialog, Page (and DataPage) and data table column headers.
