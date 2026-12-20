---
applyTo: "**/for_*/**/*.tsx, **/for_*ViewModel/**/*.ts, **/e2e/**/*.ts, **/playwright/**/*.ts"
profile: application
paths:
  - "**/for_*/**/*.tsx"
  - "**/for_*ViewModel/**/*.ts"
  - "**/e2e/**/*.ts"
  - "**/playwright/**/*.ts"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/frontend-testing.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Frontend testing

- Spec a view model by constructing it directly with fake collaborators, without React, so the spec isolates the decision from rendering.
- For a submit, cover success (close or navigate), consequential refusal (stays open with the original draft) and failure, and that a second click while pending starts nothing. Await the async work before asserting, or the assertion passes on the pre-submit state.
- Mount under the real providers only for focus, portals, gestures or navigation, and query by accessible role and name. Specs and Storybook builds do not run story `play` functions. See `cratis-specifications-test-application-ui`.
- A browser journey spec (Playwright or equivalent, colocated or in its own folder) arranges prerequisites through supported application APIs, acts through the UI and asserts what the user sees. See `cratis-specifications-observe-ui` and its browser-specification reference.
