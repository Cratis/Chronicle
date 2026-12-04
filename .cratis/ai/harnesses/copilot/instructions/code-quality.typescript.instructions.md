---
applyTo: "**/*.ts,**/*.tsx"
paths:
  - "**/*.ts"
  - "**/*.tsx"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/code-quality.typescript.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Code quality — TypeScript

- Compose new React UI with props, children and hooks. Keep rendering separate from business decisions and side effects; use generated proxies or a service instead of raw HTTP or storage in views.
- Use discriminated unions for closed state variants and check the variants exhaustively. Use an interface for extension points that genuinely admit independent implementations.
- Use public exports across features and configured aliases where available. Keep feature internals private; do not add barrels just to shorten same-feature imports.
