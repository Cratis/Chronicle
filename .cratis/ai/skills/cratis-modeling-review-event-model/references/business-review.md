<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/business-review.md -->
# Business-language review

Use this wording when the reader of the report is a business owner, product owner or domain expert rather than the team that builds the model. The review itself does not change: the same chain, the same evidence, the same confirmation of each candidate. Only the report changes. Each kept finding becomes one question the reader can answer without knowing how the system is built. Names are illustrative: a training provider registers attendees and enrolls them on courses.

## Posture

A review criticizes what exists; it does not model. Never add a missing step, rule or case to the model in the same pass as the review, even when the answer seems obvious: a gap that was quietly filled is a decision the owner never saw. Ask the question, record the answer in the report, and leave the change to the task that owns the element.

## Language rule

Write every question and every summary line so that a product owner who has never seen the model understands it at once.

| Never say | Say instead |
| --- | --- |
| Command | "this action", or the action's business name |
| Event, fact | "what is recorded", "what happened" |
| Read model, view, projection, query | "what the person sees", "this list", "this screen" |
| Slice | "this step" |
| Specification, scenario, case | "what do we expect when…?" |
| Persona, policy, gate | "who does this, and who must not?" |
| "No failure path", "no specification", "not modeled" | "What happens when this fails?", "What do we expect when…?" |

One sentence per question. Name the step or screen by its business name. Take the values in a question from the model's own inputs, for example "What happens when a coordinator registers an attendee without a name?", not "the name rule has no refusal case".

## Question categories

Go through the categories for each step in the examined path. Skip a category that does not apply, and skip a question the model already answers. No questions at all is a valid result.

| Category | Ask | Only when |
| --- | --- | --- |
| Failure paths | "Can this fail? What happens then?" "What happens if the other system does not answer?" | No refusal or failure outcome is modeled for the action or the outside call |
| Repeated business actions | "Can someone do this twice? What should happen the second time?" | The model gives a concrete reason: a value that identifies the thing, a rule implying uniqueness, a submit without confirmation, or automation that can run again |
| Preconditions | "What must already be true before this is allowed?" "Can you still cancel after the course has started?" | A state exists in which the action looks wrong and nothing refuses it |
| What the person sees | "What does the person see after this?" | The examined step itself implies a screen or list and has none: an action nothing offers, or recorded information nobody is shown |
| Examples | "What do we expect when…?", with a concrete value | A step has no agreed example, or only the successful one; ask one question for the normal case and one or two for edge cases its inputs suggest |
| Permissions | "Who does this, and who must not?" "Can someone do this on another person's behalf?" | An action changes something |
| Time and ordering | "Does the order matter here?" "Is there a deadline? What happens when it passes?" | The flow implies a wait, an expiry or a recurring moment |
| Data completeness | "Where does this value come from?" | Something shown or decided on later in the examined path needs a value that nothing supplies |
| Shapes | The questions in `references/structural-shapes.md` | A shape holds up after reading the elements involved |

## What not to raise

- **Screens a later step may supply.** A missing confirmation, list or success screen is not a finding because this step lacks it; the model may not have reached that step yet. Ask only when the gap is visible inside the examined step.
- **Notifications that may live elsewhere.** A welcome email or a notice to another party may belong to another step or system. Ask only when the model says someone is told and nothing tells them.
- **Technical fields.** Identifiers, timestamps, correlation values and version numbers are implementation decisions, not business gaps.
- **Duplicate protection the model gives no reason for.** Do not invent a uniqueness rule.
- **Intentional design.** When a case is clearly handled, move on.

## Report

Keep the technical finding for the team as "Report findings" in the skill describes, and give the business reader:

1. The steps examined, by business name.
2. The questions, in timeline order, each naming the step or screen it concerns.
3. The top themes, worded as questions ("What happens when registration fails?"), never as modeling observations.
4. One next step, only when one gap clearly outweighs the rest.

An answer is evidence for the report, not an edit. An answer that contradicts the model becomes a finding against the pinned revision.
