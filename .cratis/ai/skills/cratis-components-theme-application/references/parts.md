<!-- cratis-ai-managed: skills/cratis-components-theme-application/references/parts.md -->
# Stable component parts

Each line lists a component (or components with identical parts), then its `data-cratis-part` values with the canonical states each part exposes as `data-<state>` while that state holds. Match states by presence (`[data-open]`): most parts emit `'true'`, but adapter-rendered tooltip popups emit an empty value. Copy values exactly; most are kebab-case, some are camelCase. The same manifest ships as importable data and types, and typed `pt` keys are camelCase; both are in your language reference.

- CheckboxField / RadioButtonField: root (disabled, selected, invalid), input (disabled, selected, invalid), box (disabled, selected, invalid), indicator (disabled, selected, invalid)
- RatingField: root (disabled, invalid), option (disabled, selected, invalid), input (disabled, selected, invalid), star (disabled, selected, invalid)
- RadioGroupField: root (disabled, invalid), option (disabled, selected, invalid), input (disabled, selected, invalid), box (disabled, selected, invalid), indicator (disabled, selected, invalid)
- ChipsField: root (disabled, invalid, readonly), item (selected), remove (disabled, selected), input (disabled, invalid, readonly)
- ToggleSwitchField: root (disabled, selected, invalid), input (disabled, selected, invalid), control (disabled, selected, invalid), handle (disabled, selected, invalid)
- SliderField / ColorPickerField: root (disabled, invalid), input (disabled, invalid), value (invalid)
- NumberField: root (disabled, invalid, readonly), input (disabled, invalid, readonly)
- ComboBox: root (disabled, invalid, readonly, loading), input (disabled, invalid, readonly, open), trigger (disabled, open), popover (open), listbox, option (disabled, selected), optionLabel, optionDescription, loading, empty, failure, action, description, error (invalid)
- NumberInput / NumberInputField: root (disabled, invalid, readonly), group (disabled, invalid, readonly), input (disabled, invalid, readonly, focused), prefix (disabled, invalid, readonly), suffix (disabled, invalid, readonly), step (disabled, invalid, readonly), description, error (invalid)
- PasswordField: root (disabled, invalid, readonly), input (disabled, invalid, readonly), toggle (disabled)
- InputTextField / GuidField: input (disabled, invalid, readonly)
- TextAreaField: textarea (disabled, invalid, readonly)
- Dropdown / DropdownField / MultiSelectField: root (disabled, selected, open, invalid), value (disabled, selected, open, invalid), filter (disabled, open, invalid), trigger (disabled, selected, open, invalid), clear (disabled), popover (open), listbox (open), option (disabled, selected), multiple (disabled, selected, invalid), indicator (disabled, open, invalid)
- DatePickerInput / CalendarField: root (disabled, selected, open, invalid, readonly), group (disabled, selected, open, invalid, readonly), input (disabled, selected, open, invalid, readonly), segment (disabled, invalid, readonly), placeholder, trigger (disabled, selected, open, invalid, readonly), popover (open), dialog (open), calendar (open), header, previous, heading, next, grid, cell (selected), button-bar, today (disabled), clear (disabled)
- Button / ActionMenubar / IconButton: root (disabled, loading), spinner, icon, label
- TextInput / NumericInput / TextArea: root (disabled, invalid, readonly)
- Checkbox / Radio: root (disabled, selected, invalid, readonly), input (disabled, selected, invalid, readonly), box (disabled, selected, invalid, readonly), indicator (disabled, selected, invalid, readonly), label (disabled, selected, invalid, readonly)
- Switch: root (disabled, selected, invalid, readonly), input (disabled, selected, invalid, readonly), control (disabled, selected, invalid, readonly), handle (disabled, selected, invalid, readonly), label (disabled, selected, invalid, readonly)
- Surface / Toolbar / Skeleton / Badge: root
- Tooltip: trigger, popup (open; portalled into the overlay container, so `className` on Tooltip reaches the trigger, not the popup)
- ToggleGroup: root (disabled, invalid), option (selected, disabled, invalid), icon, label
- Tabs: root (disabled), list, tab (selected, disabled), panel (selected)
- LanguageSelector: root, option
- TagGroup: root (disabled, invalid), list, tag (disabled), remove, input (invalid)
- Breadcrumbs: root, item (selected), link (selected), separator
- Dialog / CommandDialog: backdrop (open, busy), positioner (open, busy), root (open, busy), header, title, subtitle, header-actions, close (disabled, busy), content (open, busy), busy-scope (busy), footer, confirm (disabled, busy), cancel (disabled, busy)
- ComponentPicker / ComponentHighlight: overlay, frame, name
- PresentationPropertyEditor: root, empty, property, label, input, description
- CommandStepper: root (invalid, busy), list (invalid, busy), step (selected, invalid, busy), header (disabled, selected, invalid, busy), number (selected, invalid, busy), title (selected, invalid, busy), separator (invalid, busy), panels (invalid, busy), panel (selected, invalid, busy)
- DataTableCore / DataTableForObservableQuery / DataTableForQuery: root (busy), search, search-input, table-container, cards (busy), card (selected), card-label, card-value, card-controls, card-status, table, head, header-row, header-cell (selected), header-content (selected), sort (pressed), select-all, body, empty-row, empty-cell, loading-row, loading-cell, failure-row, failure-cell, row (selected), cell (selected)
- ColumnFilterMenu: filter-trigger (selected, open, pressed), filter-popover (open), filter-menu (open), filter-actions
- TablePaginator: root, range, info, pages, page (selected), ellipsis
- Toaster: region, toast (loading, busy), icon, content (loading, busy), title, description, close, action
- EventsView: timeline, event (selected), separator, marker (selected), connector, content
- ChatSidebar: backdrop (selected, open), root (selected, open), header, back, title, close, content
- ToolbarButton: button (selected), icon, label
- ToolbarFolder: toolbar-folder (open), toolbar-folder-trigger (open), toolbar-folder-panel (open), toolbar-folder-header, toolbar-folder-title, toolbar-folder-close, toolbar-folder-tile (disabled, selected), toolbar-folder-tile-icon, toolbar-folder-tile-label
- ToolbarFanOutItem: fanout-root (open), fanout-trigger (open), fanout-panel (open)
- ToolbarSeparator: toolbar-separator
- ToolbarSection: toolbar-section, toolbar-context (selected)
- ToolbarGroup: toolbar-group, toolbar-slot, toolbar-slot-incoming, toolbar-slot-outgoing
- ToolbarLayout: toolbar-layout, toolbar-slot, toolbar-slot-incoming, toolbar-slot-outgoing
- OrderedItemEditor: root, section, sectionTitle, list, item, handle, moveUp, moveDown, label (invalid), icon, destination (invalid), remove, add, message (invalid), state, empty, status
- PropertyControls: root, group, groupTitle, groupDescription, property (readonly), label, value, input (invalid), select (invalid), unit, message (invalid)
- Message: root, icon, text
- ProgressSpinner: root (loading, busy), svg, track, range
- Avatar: root, image, fallback
- Tag: root, icon, label
- ProgressBar: root (loading, busy), indicator, label
- Chip: root, icon, label, remove
- MarkdownEditor: root (disabled, invalid, readonly, busy), toolbar, format (disabled), toggle (pressed), textarea (disabled, invalid, readonly), preview, status, suggestions, suggestion (selected)
- IconPicker: root (disabled, invalid, readonly, open), trigger (disabled, invalid, readonly, open), glyph, name, message, popover (open), dialog, title, close, search, clear, categories, category (selected), library, summary, status (loading), group, groupTitle, showAll, grid, tile (selected, disabled), tileIcon, tileName, provider, attribution
- SchemaEditor: root (readonly), header, list, property, row (selected), leading, name, nameInput (invalid), badge, typeButton, menu, menuItem, required, key (pressed), generated (pressed), accessory, remove, protected, details, add, empty, message, footer

## Component-specific attributes

These are documented hooks next to the canonical states. Each is present only while it applies.

| Component | Part | Attribute |
| --- | --- | --- |
| DatePickerInput / CalendarField | group | `data-empty` while the value is `null` |
| DatePickerInput / CalendarField | segment | `data-type`: `day`, `month`, `year`, `hour`, `minute`, `dayPeriod` or `literal` |
| NumberInput | step | `data-step`: `decrement` or `increment` |
| ColorPickerField | root | `data-inline` when `inline` is set; no built-in style reads it |
| OrderedItemEditor | item | `data-locked`, `data-dragging`, `data-drop-position` (`before` or `after`) |
| PropertyControls | property | `data-property` (the property name), `data-kind` (the property kind) |
| IconPicker | trigger | `data-missing` when the selection is absent from a ready catalog |
| SchemaEditor | badge | `data-property-type` (the property's type), for per-type tinting |

Other `data-*` attributes on the date picker's segments and calendar cells come from the underlying accessibility library and are not part of the contract.
