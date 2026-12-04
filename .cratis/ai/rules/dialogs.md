---
applyTo: "**/*.tsx"
profile: application
paths:
  - "**/*.tsx"
---
<!-- cratis-ai-managed: rules/dialogs.md -->

# Dialogs

Return focus to the modal trigger. Register fields by command property. Preserve drafts and show refusals; close only on the intended outcome. For Components `CommandDialog`, prefer its built-in command submission and omit `onConfirm` unless the caller needs a close decision after success. If provided, return `true` to allow closing; otherwise it stays open. See **cratis-components-submit-form** for wiring.
