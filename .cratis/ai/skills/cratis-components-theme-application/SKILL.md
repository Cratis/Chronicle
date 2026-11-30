---
name: cratis-components-theme-application
description: Use when loading the baseline Components styles or overriding theme tokens for an application or panel. Not for keyboard or accessible semantics (use cratis-components-accessibility).
compatibility: Requires @cratis/components and a CSS bundler that resolves package imports.
---
<!-- cratis-ai-managed: skills/cratis-components-theme-application/SKILL.md -->

# Load the theme and change one area's color

Use a theme token for a color change, scoped to the smallest wrapper that should inherit it.

1. Add `host.css` beside `main.tsx` and import `./host.css` from that entry point. Keep the single `CratisComponentsProvider` from `@cratis/components` around the app; do not mount a second provider to change colors.
2. Load tokens, component styles and the baseline theme in that order. For a plain scoped wrapper, set its inherited tokens in unlayered CSS after the imports:

```css
@import '@cratis/components/tokens';
@import '@cratis/components/styles';
@import '@cratis/components/theme';

@media (forced-colors: none) {
    .author-admin {
        --cratis-primary-color: #651d9b;
        --cratis-primary-color-text: #fff;
    }
}
```

3. If the host uses cascade layers, declare the order before any stylesheet is parsed (for example in a `<style>` in the host document). Put Cratis above the product reset and below product utilities. The first declaration fixes the order; later imports cannot change it.

```css
@layer properties, theme, base, cratis-theme, cratis-components, cratis-utilities, components, utilities;
```

4. Put `className="author-admin"` on the authors section. Inspect the computed token on a control inside and outside the wrapper; only the inside control should inherit the override.

Choose [a palette override](references/palette.md) when colors must match across the app, a subtree forces a scheme, or the product owns the whole theme.

## Choose this when styling one part of a component

Use `.author-admin [data-cratis-part='header-content'] { font-weight: 600; }` for the content inside a table header. Don't target private DOM nesting or internal vendor nodes.

## When it goes off the usual path

- **Controls look unstyled:** verify that the entry stylesheet loads and the Components provider wraps the surface before adding a vendor theme. Remove legacy vendor CSS and packages only if the host no longer uses them directly.
- **A ComboBox rule misses the listbox:** the popover is portalled outside the wrapper. Set `pt={{ popover: { className: 'author-options' } }}` on that ComboBox, then target `.author-options [data-cratis-part='optionLabel']` and `.author-options [data-cratis-part='optionDescription']` in `host.css`. Don't rely on the popover being a descendant of `.author-admin`.
- **A palette override fights system colors:** keep the override within `@media (forced-colors: none)`.

## Related skills

- For the complete host setup, use `cratis-arc-react-bind-slice` from the Arc React profile.

For a renderer-specific requirement rather than a color change, read [Select an adapter](references/renderer-adapters.md).

If controls have no layout, check CSS before changing JSX: import tokens, then structural styles (or base plus the area sheets, including DataPage for split details), then the baseline theme or product CSS. JS imports do not load those styles. Target documented parts, not guessed DOM class names; a typed `pt` key is not necessarily the DOM marker. Normal unlayered CSS overrides layered rules. The provider configures messages and icons, not CSS themes.

Tailwind is optional, not the default for new apps. Keep static styling in CSS and reserve inline `style` for runtime-computed values.
