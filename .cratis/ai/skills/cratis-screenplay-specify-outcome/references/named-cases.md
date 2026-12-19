<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/named-cases.md -->
# Check one rule across independent cases

Use a case table when every step is identical and only the values change:

```play excerpt
specification RefusingVariants
  parameter day Date
  parameter reason String
  parameter message String
  case Yesterday day = "2026-10-04"
    reason = "Check-up"
    message = "Visits cannot be booked in the past"
  case NoReason day = "2026-10-06"
    reason = ""
    message = "Say why"
  given clock "2026-10-05T10:00:00Z"
  when BookVisit
    visitId = "11111111-1111-4111-8111-111111111111"
    day = case.day
    reason = case.reason
  then error case.message
```

- **Parameters.** `parameter <name> <Type>` declares a column; `parameter days Date[]` declares a collection column. `optional` allows a literal `null`, never an omitted assignment. An unused parameter warns (`PLAY0588`).
- **Cases.** `case <Name>` is one row. Write the first assignment inline or indented, and indent the rest beneath it. Assign every parameter exactly once with a concrete value. For a collection, use an indented property block of `item` entries, or `<parameter> none` for an empty list. Pass it as `case.<parameter>` to a compatible collection target. Rows run in case order.
- **Using a value.** `case.<parameter>` fills a whole value position in `given`, `when` or `then`, including `for`, query arguments and `then error case.<parameter>`. It cannot replace a caller, a clock, a redelivery locator, a declaration name or a member inside a structured literal.
- **Addresses.** Each case runs as `<Specification>_<Case>`: here, `RefusingVariants_Yesterday` and `RefusingVariants_NoReason`. `--filter` with the specification's address runs every case; with a case address it runs that one only.

Use separate specifications when the cases differ in steps. Examples include a different caller, an extra `given`, or success in one case and refusal in another.
