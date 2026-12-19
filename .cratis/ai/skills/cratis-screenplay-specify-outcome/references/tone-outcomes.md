<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/tone-outcomes.md -->
# Tone outcomes

## Contents

- Asserting tones
- Fixed clock filters and calendars

## Asserting tones

For a query with a `tone <name>` block, pin `given clock` and `given time zone` and assert the generated `<name>` words and `<name>Tone` in the `result` blocks; an unmatched row without `otherwise` asserts `null` for both.

Cover overdue, due today, future and the no-fallback row.

## Fixed clock filters and calendars

A query with `filter <field> <op> today|now …` returns only the rows that pass. Pin `given clock`, add `given time zone` when the query has a `calendar`, seed rows on both sides of the boundary and assert only the survivors in `result`.

```play excerpt
specification OnlyYesterdaysRowIsDue
  given time zone "Pacific/Auckland"
  given clock "2026-03-10T12:00:00Z"
  given readmodel DueRow
    dueRowId = "a"
    dueOn = "2026-03-10"
    touchedAt = "2026-01-01T00:00:00Z"
  when query ListDue
  then result
    dueRowId = "a"
```

At that instant it is already 11 March in Auckland, so `dueOn < today` keeps the 10 March row. Repeat with a zone where it is still 10 March and assert `then no result`. Also cover a `DateTime` row exactly on and just past the `now - 7 days` edge.
