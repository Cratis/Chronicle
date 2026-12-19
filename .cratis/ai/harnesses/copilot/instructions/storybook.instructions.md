---
applyTo: "**/*.stories.tsx"
profile: application
paths:
  - "**/*.stories.tsx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/storybook.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Storybook stories

- Keep stories deterministic with fixed props and fake data, never backend calls, so they render the same everywhere. Put the provider, Components styles and router decorator (a `MemoryRouter` for components that use links or navigation) in the Storybook preview, not in each story.
- Type the default export with `satisfies Meta<typeof Component>`, so story args keep the component's prop types. Start with a controllable default and add a variant only for a visibly or behaviorally distinct state.
- Drive user-dependent state with a `play` function that queries by role and name. Opening the story replays it and the story test run executes it in CI, but a Storybook build runs none, so only the test run is evidence. See `cratis-specifications-observe-ui`.
- With the Arc story kit (`@cratis/arc.react/stories`), import `@cratis/arc.react/stories/styles.css` once in the preview, since its components do not load it; it is dark unless an ancestor sets `data-theme="light"`. Lay out showcase stories with `StoryContainer` (`size` `sm`, `md` or `lg`; `asCard` for a card surface), `StorySection` to group related content, `StoryGrid` for a responsive grid, `StoryDivider` between sections and `StoryBadge` (`variant` `success`, `warning`, `error` or `info`) for status labels.
