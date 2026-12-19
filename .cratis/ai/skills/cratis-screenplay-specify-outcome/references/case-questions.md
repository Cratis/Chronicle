<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/case-questions.md -->
# Questions that find the missing cases

Use this when the examples come from a conversation with the people who own the behavior, or when you interview one of them yourself. Take one command or view at a time and ask in the order below. Each answer becomes a row in the [coverage worksheet](coverage-worksheet.md): a named case to write, a reason the concern cannot arise, or an open question with an owner. A case sketched in conversation is not coverage until a specification with that name passes.

Names are illustrative: a studio schedules workshops and guests book seats.

## For each command

| Ask | The answer gives you |
| --- | --- |
| When everything is in order, what is true afterwards that was not before? | The happy path: every event produced, with its values. |
| Which values would you refuse, and what would you tell the person? | One accepted and one refused example per rule, with the exact message. |
| Who can reach this but must not do it? | A denial case per answer. If no gate refuses that caller, record a gap in the model instead of writing a case that cannot fail. |
| After which earlier facts must this be refused? | State violations: booking a seat on a cancelled workshop, cancelling twice. These are the cases most often missed. |
| What if someone does this again when it is already done? What if two people want the last one, and what does the second see? | A repeated business action and a competing claim, each written as a sequence: the first action is a given fact, the second is the action. A request that is delivered twice or two callers racing is not a case here; see [scenario discipline](scenario-discipline.md). |
| Which inputs change the result, and what happens on either side of the boundary? | Alternative paths, with a value just inside and just outside each limit. |
| Can facts arrive late or out of order? What if the other party refuses or never answers? | Ordering and failure outcomes. Each is an outcome recorded as a fact, not an exception. |
| Can this be undone, and what must undoing release? | Compensation. A reversal the business has and the model lacks is a missing event: stop and return to the model. |

## For each view

- What does the screen show after each fact? Walk one row through its states aloud, including the forks (booked, then attended or cancelled, never both).
- What must disappear, and which neighbouring row must survive?
- What does a caller who may not look see?

## Before you stop

- Read each case back in the owner's words: the given facts, the action, the outcome. Do not perfect a case in the conversation; capture it with its open question and move on.
- For every role named, ask what that role must not be able to do, and check that a case shows the refusal.
- An answer of "that cannot happen" needs the reason written down. If the reason is a rule, the rule needs a case.
