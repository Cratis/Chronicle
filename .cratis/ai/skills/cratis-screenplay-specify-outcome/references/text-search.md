<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/text-search.md -->
# Text search outcomes

## Contents

- Calling a search filter
- What to specify

## Calling a search filter

A text search filter (`filter search String optional matching …`) takes `search = "…"` like any filter, in a `when query` action.

## What to specify

Matching is case-insensitive. `""` or an omitted argument returns every row, and the server does not trim. So specify:

- `search = "FRANK"` finding `Frank Herbert`.
- `search = ""` returning all rows.
