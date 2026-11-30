---
applyTo: "**/for_*/**/*.{ts,tsx}"
profile: application
paths:
  - "**/for_*/**/*.ts"
  - "**/for_*/**/*.tsx"
---
<!-- cratis-ai-managed: rules/frontend-testing.md -->

# Frontend testing

Exercise the interaction and assert what the user observes. Run the relevant spec project; building a story does not execute its play function. Follow adjacent Vitest assertions; for a Storybook `play` interaction, use the instrumented assertions from the project’s Storybook test entry point.
