---
applyTo: "**/*.ts,**/*.tsx"
paths:
  - "**/*.ts"
  - "**/*.tsx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/code-quality.typescript.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Code quality — TypeScript

- Model closed state as a discriminated union whose variants carry only their valid payload, narrowed by an exhaustive `switch` on the tag, not a string plus optional fields: the compiler then rejects impossible states.
- Import across features only through their public exports or configured aliases and keep feature internals private. Do not add a barrel to shorten same-feature imports or hide imports from many features; the latter signals a responsibility to recheck.
- In React, wrap or compose a component through props, children and hooks instead of subclassing it, and keep business decisions, raw HTTP and storage out of views; use generated proxies or a service.
- Catch render failures with an error boundary (it does not see refused commands), report API errors through one shared notification path rather than per-component toasts, and put logging and analytics at router or global error boundaries.
