<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/scenario-narrative.md -->
# Tell a slice's specifications to a business reader

Use this when someone who owns the behavior, and does not read `.play`, needs to confirm what a slice does: a review, a read-out or onboarding. The narrative retells what the specifications prove. It adds nothing they do not state.

Names are illustrative: a studio schedules workshops and guests book seats.

## Before you write

1. Run the slice's specifications. Tell only those that passed.
2. Group them; do not retell them one by one:
   - **Purpose:** what the slice is for, in one sentence.
   - **Normal flow:** the specifications that end in a new fact or the expected view state.
   - **Rules:** what each scenario's givens or input change about the outcome. Several scenarios that show one rule become one statement.
   - **Refusals:** each refused or denied scenario, with its message.
   - **Lifecycle:** how one thing moves through its states, taken from the view, state machine or workflow specifications in the order the facts happen.
3. Keep only the deciding values (see [scenario discipline](scenario-discipline.md)): the one seat, the date past the deadline. Leave the rest out.

## Write it

Use this order and omit a part the slice has nothing for:

```markdown
## Booking a seat

A guest books one seat in a scheduled workshop.

### Normal flow
Robin books a seat in "Pottery basics", which has 12 seats. The booking is recorded and 11 seats are left.

### Rules
- A seat may only be booked while the workshop has seats left. With one seat and Sam already booked, Robin's booking is refused.
- A guest must be signed in as an attendee to book.

### What is refused
- Booking a full workshop: "The workshop is full".
- Booking without the attendee role: access is denied.

### Lifecycle
A scheduled workshop shows its seats. Each booking takes one away. A cancelled workshop is no longer listed.
```

- State each rule as a sentence the reader could repeat: "X must …" or "X may only … when Y". Put its example straight after it.
- Use the reader's words. Say "booking a seat", not `BookSeat`; "the list of workshops", not the read model's name. Leave out identifiers unless the reader uses them. Quote a refusal message exactly, because the reader will see it.
- Write in the language the reader uses. Keep a declared message in the language it is declared in.
- Write no "Scenario 1, Scenario 2", no Given/When/Then keywords and no specification names.

## Account for every specification

List the slice's specification addresses and check each one off against a sentence of the narrative. A case table counts once per rule, not once per case.

A specification that did not pass, or that covers a technical guarantee, is not told. Report it beside the narrative with its address and the reason.

## Keep open points out

The narrative states proven behavior only. A missing case, an unanswered question or a rule the owner doubts goes in the [coverage worksheet](coverage-worksheet.md) with an owner. A reader must be able to take every sentence of the narrative as true today.

## Where it goes

Give the narrative to the reader in your reply or hand-off. It is derived text, so write it again whenever the specifications change.

Exception: when the owner asks to keep it with the model, store it as the slice's `documentation` block (a `markdown` fence, see `cratis-screenplay-declare-slice`). A slice takes one such block, so add the narrative to what the block already holds and, on a later run, replace only the narrative part. Run the specifications again afterwards; the block is report-only and changes no result.
