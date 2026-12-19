<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/destination-repairs.md -->
# Review repairs to command destinations and routes

A destination identifies the instance receiving a fact (`for`); a route classifies that fact (`stream` and its key). Review them separately. Use `cratis-screenplay-edit-workspace` to open the workspace and preview and apply MCP changes with revision checks.

## Mixed destinations (`PLAY0470`)

This is an invalid model, not a model with a proven route you can preserve. Confirm which instance every event production should address with the model owner before editing.

1. Check `repair-capabilities.intentActions` for `PLAY0470`; page the `repair-intents` view of `read-workspace` at the current revision. Collect every production occurrence of that command, including conditional, repeated and already explicit entries.
2. Call `propose-repair` with both expected revisions, `diagnosticCode: "PLAY0470"`, the command handle as `subject`, and canonical formatting consent. Submit `destinationIntent` with `version` from the advertised `intentVersion` and a `productions` entry per occurrence: its `subject`, a typed `for` expression, and a `route` confirmation (`kind: "Legacy"` or `kind: "Named"` with exact `source` and `stream` handles). Use `syntax-schema` for expressions. Keep existing explicit expressions and routes unchanged; this repair only fills missing destinations. Do not request `pinRepairEvidence` or authoring-only validation.
3. In `read-proposal`, review `production-destinations`, `production-destination-identities`, `before`, `after`, `diagnostics` and `executable-diagnostics`. A binding candidate establishes the selected destinations; neither preservation of runtime behavior nor admission by the target follows. Apply only the exact reviewed proposal. Re-propose after source, catalog or referenced attachment drift.

If the intent repair is unavailable, use a reviewed typed edit to supply all destinations. Do not use fix-all or silently choose the command identifier for every production.

## Omission advice (`PLAY0478`)

This is advice for a plain production that omits `for` when the command has an identifier. Use the typed `propose-repair` to insert `for <identifier>` only if that instance is the intended destination. Leave a deliberate allocation alone. Preview and apply separately.

## Identical production override (`PLAY0664`)

The typed `propose-repair` removes the redundant override, so the production inherits the command route. Review the proposed removal before applying. Do not use this repair for a genuinely different route.
