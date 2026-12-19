<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/data-bound-title.md -->
# Data-bound title

## Contents

- Binding
- Example

## Binding

- `title "<fallback>"|$strings.<key> from data <ReadModel>.<property>`: the heading and breadcrumb show the loaded item's property.

The fallback is required: it is shown until data loads, with no item, for an empty value and wherever the screen is named without an item (navigation).

The source must be one of the screen's own single-item `data` directives (an optional result is fine) and a property path on its read model.

Only the screen's heading title binds, never a section heading.

It runs no second query and widens no access.

Refused: a missing or ambiguous source `PLAY1193`, an unknown property `PLAY1194`, a collection or another binding source `PLAY1195`.

Workspace rename refuses rather than leaving the binding stale.

## Example

```play excerpt
screen ProjectTasks
  title "Project" from data ProjectView.name
  data ProjectView via query GetProject by projectId
```
