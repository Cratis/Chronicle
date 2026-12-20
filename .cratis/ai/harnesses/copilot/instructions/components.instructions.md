---
applyTo: "**/*.tsx"
profile: application
paths:
  - "**/*.tsx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/components.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Components

- Use the Cratis Components control where one exists, imported from its `@cratis/components/<Area>` subpath, so focus, theming and localized messages stay consistent; the package root holds only the provider and configuration. Give each controlled value one owner, so the control and its parent never disagree. See `cratis-components-choose-control`.
- Mount `CratisComponentsProvider` with `toaster` and `DialogComponents` once at the application root, and load the Components stylesheets once, never per screen. A missing one fails silently: toasts never show, confirmations resolve `Cancelled` and controls render unstyled. See `cratis-components-coordinate-feedback`.
- Style through `--cratis-*` tokens, `pt` keys and `data-cratis-part` attributes, never internal class names, DOM structure or hard-coded chrome colors, so themes and dark mode keep working. Keep static styles in the component's CSS file; use inline `style` only for runtime values. See `cratis-components-theme-application`.
- Rules load by file pattern: apply `dialogs` to any component that renders `CommandDialog`, `StepperCommandDialog` or `Dialog`, whatever its file name.
- Give a component folder with subcomponents, hooks or nontrivial state a `README.md`. Read it before changing the component and update it when state ownership or extension points change.
