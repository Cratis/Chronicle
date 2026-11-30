---
applyTo: "**/*.stories.tsx"
profile: application
paths:
  - "**/*.stories.tsx"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/storybook.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Storybook stories

Colocate stories with reusable presentational components. Use deterministic props, not live Arc hooks or a backend. Use **cratis-specifications-observe-ui** for application behavior; stories are visual coverage and documentation.

- Use the app's Cratis Components styles and `CratisComponentsProvider` in the preview. The CSS exports are `@cratis/components/tokens`, `@cratis/components/styles` and `@cratis/components/theme`. Add one toaster when showing notifications. Decorate router-dependent stories with a `MemoryRouter`.
- Use `satisfies Meta<typeof Component>`, `StoryObj<typeof meta>` and the `autodocs` tag. Document props in their source; use `argTypes` for overrides, not to repeat inferred controls. Fix new accessibility violations.
- Start with a controllable happy-path story. Showcase meaningful variants, state or composition without a story quota. If using the Arc story kit (`@cratis/arc.react/stories`), import `@cratis/arc.react/stories/styles.css` once in the preview. `StoryGrid` wraps automatically; `StorySection` takes child content, not a `label` prop.
- Use `fn()` from `storybook/test` for tracked callbacks. Add a `play` interaction for meaningful owned state, not for static atoms or third-party overlay internals. Query by role where possible.
- Run the repository's Storybook build for build-time coverage. It does not execute `play` assertions; report the interaction or behavior check separately.
