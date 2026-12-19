<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/coverage-worksheet.md -->
# Account for each modeled command and view

List every command and every view once. Where one of its obligations has a different disposition from the rest, give that obligation its own row.

- **Commands.** Derive the obligations from `validate`, `authorize`, `reads`, constraints and `produces`.
- **Views.** Derive them from the projection's joins, keys and removals, and from the behavior of each query.

Passing examples alone do not show that every command and view was considered. For an MCP handoff, keep the selectors, `proposalId` if any, and `sourceRevision` with the passing addresses and tracked gaps. Use one revision across all pages; do not combine results from different revisions.

Give each obligation exactly one disposition:

- **Executed:** name the specification address (or backend test for a performer query) and case that the report shows passed. A missing result is not executed even if the overall run passed.
- **Not applicable:** say why the concern cannot arise for this artifact.
- **Open domain question:** name the owner and track the question. Do not claim acceptance for it.
- **Target-engine gap:** record the unsupported capability and reason, and where it will be proven at the first executable boundary. It does not count as passed.

| Modeled artifact | Obligation from the model | Disposition |
| --- | --- | --- |
| `ScheduleWorkshop` command | `produces` routes `WorkshopScheduled` to the requested workshop | Executed: `SchedulingPottery` passed |
| `ScheduleWorkshop` command | `seats > 0` rule | Executed: `RefusingNoSeats` passed |
| `BookSeat` command | `authorize CanBook` | Executed: `DenyingAGuest` passed |
| `SeatsLeft` view | Join isolation | Not applicable: one row per workshop, no joins |
| `SeatsLeft` view | `remove with WorkshopCancelled` leaves other workshops intact | Executed: `RemovingACancelledWorkshop` passed |

## Count only meaningful cases

A row belongs in the worksheet only when the owner of the behavior would care that the case behaves as specified. Apply the same test to what exists and to what is missing:

- Do not add a row for a technical guarantee, and do not report one as missing. The list is in [scenario discipline](scenario-discipline.md).
- A specification that repeats another, or that can only pass, proves no additional row. Name one specification per row.
- A case that cannot occur in this business is **Not applicable**, with the reason.

## Report coverage per slice

Report coverage for each slice as two counts:

- **Derived:** every row of the slice except those marked Not applicable.
- **Specified:** the derived rows marked Executed.

Write it as "4 of 5 cases specified". Open domain questions and target-engine gaps are derived and not specified. Never round up or leave a row out to improve the figure; it tells the owner what to specify next. A slice with no rule and one passing specification for its one outcome is 1 of 1.

For each derived row that is not specified, state the missing case in one short sentence each for the given facts, the action and the outcome, in the model's own names. Use a concrete value only when the model or the owner supplies it; leave a part out instead of guessing. List the most important first.

| Slice | Specified | Missing case |
| --- | --- | --- |
| `BookSeat` | 2 of 3 | Given a cancelled workshop, when a guest books a seat, then the booking is refused. Open domain question for the studio owner: with which message? |
