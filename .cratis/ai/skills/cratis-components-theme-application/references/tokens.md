<!-- cratis-ai-managed: skills/cratis-components-theme-application/references/tokens.md -->
# Components tokens

`@cratis/components/tokens` declares these semantic variables with light defaults on `:root`; the optional `theme` remaps them per scheme. Assign product values to the `--cratis-*` names directly, using the selector blocks in [palette](palette.md).

- **Core colors:** `--cratis-primary-color`, `--cratis-primary-color-text`, `--cratis-primary-300`, `--cratis-primary-400`, `--cratis-primary-500`, `--cratis-primary-600`, `--cratis-primary-600-text`, `--cratis-green-500`, `--cratis-orange-500`, `--cratis-red-500`.
- **Primary action:** `--cratis-action-background`, `--cratis-action-background-hover`, `--cratis-action-background-active` and `--cratis-action-text`. Set all four together. The optional `--cratis-action-foreground` colors secondary dialog button text; it falls back to the action background.
- **Status pairs:** `--cratis-{info,success,warning,danger}-background`, each with its `-text`. The optional `--cratis-{info,success,warning,danger}-foreground` sets status text on outline, ghost and link buttons.
- **Surfaces:** `--cratis-surface-ground`, `-section`, `-card`, `-overlay`, `-hover`, `-border`, `-0`, `-100`; `--cratis-control-background`, `--cratis-control-border`.
- **Text and highlight:** `--cratis-text-color`, `--cratis-text-color-secondary`, `--cratis-highlight-bg`, `--cratis-highlight-text-color`.
- **Focus:** `--cratis-focus-ring`, `--cratis-focus-outline`, `--cratis-focus-outline-offset`. The optional `--cratis-focus-ring-inset` applies to list and menu items.
- **Shape, type and size:** `--cratis-border-radius`, `--cratis-corner-sm|lg|xl|full`, `--cratis-font-size-xs|sm|md`, `--cratis-type-weight-medium|semibold|bold`, `--cratis-control-height` (plus `-small`, `-large`), `--cratis-disabled-opacity`. Not every component reads the corner, font-size and weight scales.
- **Elevation and backdrop:** `--cratis-shadow-subtle`, `-overlay`, `-dialog`, `-toast`; `--cratis-maskbg` (dialog and sidebar backdrops).
- **Overlay stacking:** `--cratis-z-index-dialog` < `-overlay` < `-filter` < `-tooltip` < `-toast`. Move the whole range together to fit a host overlay system.
- **Component tokens:** `--cratis-number-input-adornment-color`, `--cratis-number-input-step-background` (plus `-hover`), `--cratis-shadow-card` (selected ToggleGroup option), `--cratis-filter-option-list-max-height`, `--cratis-canvas-minimap-grid-color`, `--cratis-canvas-minimap-item-color`, `--cratis-font-mono` (MarkdownEditor), `--cratis-schema-editor-type-*` (`string`, `number`, `boolean`, `date`, `time`, `unique-identifier`, `object`, `string-array`, `number-array`, `object-array`, `text`) and `--cratis-schema-editor-concept-background` / `-text`.
- **Arc validation colors:** the theme's dark schemes also remap `--color-error` and `--color-error-bg`, so Arc validation messages stay readable.

The token layer does not read `--surface-*`, `--text-color`, `--primary-color` or `--p-*` variables. Assign product values to `--cratis-*` directly.
