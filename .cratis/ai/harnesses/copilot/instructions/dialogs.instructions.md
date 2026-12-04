---
applyTo: "**/*.tsx"
profile: application
paths:
  - "**/*.tsx"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/dialogs.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Dialogs

Return focus to the modal trigger. Register fields by command property. Preserve drafts and show refusals; close only on the intended outcome. For Components `CommandDialog`, prefer its built-in command submission and omit `onConfirm` unless the caller needs a close decision after success. If provided, return `true` to allow closing; otherwise it stays open. See **cratis-components-submit-form** for wiring.
