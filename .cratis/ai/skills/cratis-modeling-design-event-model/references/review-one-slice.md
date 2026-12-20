<!-- cratis-ai-managed: skills/cratis-modeling-design-event-model/references/review-one-slice.md -->
# Review one slice

## Contents

- Follow a value, including its address
- Read back the examples
- Bound a change

Use one instance to follow a decision into its result. A walkthrough may span several slices: the agent opens a ticket, then sees it in the open-tickets list. A specification proves **one** slice: the opening example expects an addressed fact; the list example starts with that fact and expects a row. Neither needs to test the other's decision again.

## Follow a value, including its address

For `OpenTicket`, the agent acts; the agent's user ID is not the `TicketId`. The support desk owns the vocabulary, and the individual ticket owns this history. `TicketOpened` names the event type, not the ticket. A collection query over many tickets does not turn their histories into one list history.

Let T stand for `11111111-1111-4111-8111-111111111111`. Start with T unused. The following trace explains the `OpenTickets` result from one opening:

| Value | Source | Mapping | Consumer | Gap to settle |
| --- | --- | --- | --- | --- |
| T | The new-ticket dialog generates a fresh ID for the ticket | Command `Id` addresses the append; the projection takes the event source ID from the event context as the row ID | `OpenTickets` returns row T | None for this route; do not add `Id` to the payload |
| Printer offline | The agent types the title in the form | Command `Title` becomes `TicketOpened.Title` (text), then `TicketSummary.Title` on the row | The open-tickets list shows Printer offline | No wording change in this example |
| Opened date, if newly requested | Not in the agreed result | Does the reader mean when the fact was recorded or a business date someone supplies? | Proposed date column | Ask before choosing a source or derivation |

Trace inputs **to the decision** as well as outputs. Ask "which decision would fail if this input changed?" If blank titles are refused, the command needs the submitted title before deciding; the visible list cannot tell whether the command refused or the projection lagged. If an outcome depends on prior history, name the facts and how to select the right instance. A fresh ID in the request is not evidence that no facts exist at that address. A missing origin blocks acceptance of the result that relies on it, not unrelated slices.

Whose next action would be wrong if the answer were stale? A delayed list may leave the agent waiting; if opening must reject a duplicate, the list is not proof at commit time that no such ticket exists. Use a constraint or a decision read for that rule, not the view.

Trace in the other direction too: who uses each proposed fact? If several facts contribute to a display-only "ready" badge, derive the badge in the view. Ask for a new fact only if the domain recognizes a transition and can name a decision, historical question or outside consumer that needs it. If an observer polls an unchanged outside record twice, do not record two incidents. Describe what changed, for whom, rather than recording that the poll ran.

## Read back the examples

Give the rule, concrete setup, action (if any) and expected result. Ask the owner what changes when one significant value differs:

- **Refusal, if agreed:** same unused T, blank title instead of Printer offline. The command explains the title rule and no fact is appended to T.
- **Response without an append:** for an authorized `EstimateWait` request, agree the returned estimate and explicitly expect no facts. A response is not an event.
- **Successful no-op, for an import that records first sight:** the monitoring system has already supplied alert M. Seeing that same record again succeeds without a second `IncidentReported`. Whether the follow-up automation can receive the first fact twice is a different question: should a second ticket be requested?

If interpretations differ, ask each participant to predict the result when just one value changes. Reopen the example if answers differ; agreement does not authorize execution.

Ask about missing, duplicate or out-of-order observations when the answer changes a decision. For example, if the monitoring system sends two different severities for M out of order, which observation counts as current, and what evidence establishes that? Leave the answer open if the source supplies no ordering information.

On a representative stream, count adjacent identical payloads of the same event type and compare the measured volume with the expected event-volume budget. Investigate unexplained repeats before adding a counter or reaction.

## Bound a change

Walk the affected steps in the order the person experiences them; mark each as unchanged, needing change or proposed. For an unexplained control ask: "For this row, what changes when you use it, and what would you see if that could not happen?" If the desk wants a different display title, does the opening decision change, the stored fact, or only the projection? Trace the changed value through the producing decision, existing histories, row key, query, UI and public mappings that actually consume it. Revisit the affected examples with their owner; leave independent slices alone. Report the rule that changed, its consumers and any result still awaiting a decision.
