---
applyTo: "**/*.tsx"
paths:
  - "**/*.tsx"
profile: application
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/components.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Components

Import controls from documented public entry points. Give each controlled value one owner. When UI is missing, check the provider, structural styles or toast host as applicable. Check each icon prop for the required shape.

Keep component-owned static styling in CSS and apply classes or documented parts. Reserve inline `style` for runtime-computed values such as pixel positions.

## README.md for complex components

A component folder with subcomponents, hooks or nontrivial state must have a `README.md`. Read it before changing the component. Document the hierarchy, state ownership, design decisions, styling conventions and extension points. Update it in the same change whenever state ownership or extension points change.
