<!-- cratis-ai-managed: skills/cratis-components-theme-application/references/palette.md -->
# Override the baseline palette

Choose this when the same palette should apply across the app. Put these rules after the three imports, outside `@layer`. Match the baseline selectors so the later value wins on the root and in themed subtrees. Wrap all three rules in `@media (forced-colors: none)` to preserve system colors in forced-colors mode.

```css
@media (forced-colors: none) {
    :root, .cratis-theme, :root.cratis-light, :root.cratis-dark.cratis-light,
    :root.cratis-light .cratis-theme:not(.cratis-dark), .cratis-theme.cratis-light,
    .cratis-dark .cratis-theme.cratis-light {
        --cratis-primary-color: #0f766e;
        --cratis-primary-color-text: #fff;
    }

    :root.cratis-dark, .cratis-dark .cratis-theme, .cratis-theme.cratis-dark {
        --cratis-primary-color: #5eead4;
        --cratis-primary-color-text: #030712;
    }

    @media (prefers-color-scheme: dark) {
        :root:not(.cratis-light), .cratis-theme:not(.cratis-light) {
            --cratis-primary-color: #5eead4;
            --cratis-primary-color-text: #030712;
        }
    }
}
```

Inspect a control that uses both primary tokens, such as the chat topic start button. Switch between light and dark mode and check the computed text and background colors on the button itself. Normal-sized text should have at least 4.5:1 contrast in both modes.

Choose this when the product design system owns the entire palette and scheme behavior: keep the `tokens` and `styles` imports but omit `@cratis/components/theme`. Map the `--cratis-*` roles to product tokens in unlayered CSS after the imports. The product then supplies its own light, dark and forced-colors treatment; the baseline scheme classes no longer supply colors.

## Scope action colors to a themed panel

Override the action tokens on the panel wrapper itself. Match the explicit-light selector when the panel is light inside a dark theme. Pair `--cratis-action-text` with all three backgrounds; do not set ordinary panel `color` as a substitute.

```css
@media (forced-colors: none) {
    .cratis-theme.cratis-light.operator-admin,
    .cratis-dark .cratis-theme.cratis-light.operator-admin {
        --cratis-action-background: #92400e;
        --cratis-action-background-hover: #78350f;
        --cratis-action-background-active: #451a03;
        --cratis-action-text: #fff;
    }
}
```

Apply `cratis-theme cratis-light operator-admin` to the light panel, not the page root. Inspect the computed action colors on a nested button in light, dark and forced-colors modes.
