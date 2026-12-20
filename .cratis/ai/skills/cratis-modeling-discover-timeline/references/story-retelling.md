<!-- cratis-ai-managed: skills/cratis-modeling-discover-timeline/references/story-retelling.md -->
# Retelling the story

A retelling reads the timeline back as numbered sentences about who hands what to whom. It leaves out facts, addresses and certainty labels, so the owner can check the flow of work without learning the ledger. It does not replace the readback: retell first, apply the corrections, then read the timeline back for confirmation. Names are illustrative (a bike repair shop).

## Write the sentences

Each sentence has the form **actor does work object to actor**, with one verb in the present tense.

1. The customer hands the bike to the counter clerk.
2. The counter clerk passes the repair ticket to the mechanic.
3. The mechanic sends the quote to the customer.
4. The customer gives approval to the mechanic.
5. The mechanic reports the finished repair to the counter clerk.
6. The workshop system shows the repair status to the customer.
7. The counter clerk returns the bike to the customer.

- **Actors are roles**, never named people and never screens: "counter clerk", "mechanic". A system or an outside party can be an actor ("workshop system", "payment provider"). Use the same name for the same role in every sentence.
- **Work objects are business nouns**: "quote", "repair ticket", "bike". Never use a command or fact name such as "approve quote" or "quote approved". Those belong to the ledger.
- **One sentence per thing that happens in the business**, in story order. Number them. Give two sentences the same number only when the two things happen in parallel.
- **The receiver or the work object can be missing, never both.** "The mechanic inspects the bike" is a sentence.
- **Tell only what the timeline holds.** A step nobody told you about is not a sentence: list it under the retelling as an open question with its owner.
- **Keep one story to between 3 and 15 sentences.** A longer story usually holds two stories; see One story or two below.

Each ledger row gives one sentence:

| Ledger row | Sentence |
|---|---|
| A person asks and a fact is recorded | the person does the work object to whoever receives it |
| Someone sees a result | the system shows the work object to that person |
| A trigger with no person (deadline, schedule) | the system does the work object to whoever it reaches |
| An outside party hands something over | the outside party reports the work object to the business |

## Model what the retelling corrects

Ask the owner to correct the sentences, not the ledger. When a sentence is missing an actor, a work object or a receiver, ask for one thing at a time: who does it, what do they do, with which work object, to whom, and what happens next. Then change the timeline:

| The owner | Change the timeline |
|---|---|
| adds a sentence | Add a step. Ask what became true and in whose history. |
| renames an actor or a work object | Use that word in every step. The ledger keeps the owner's vocabulary. |
| reorders sentences | Reorder the steps, and ask again which earlier fact made each moved fact possible. |
| says a sentence is wrong | Ask what happened instead, and change that step. |
| says a step did not happen, or leaves it out when repeating the story | Do not delete the step yet. Name the step and its fact, and remove it only when the owner confirms, because an omission is not a decision and the fact may already be confirmed. |
| says something the timeline contradicts | Show both statements and ask which holds. |

The retelling is done when the owner has no further corrections and every correction is a changed step or an open question with an owner.

## One story or two

A branch is one of two things. Decide which before you order the facts around it.

- **Decision point: one timeline.** One request or one trigger ends in one of several outcomes that exclude each other, and the rest of the story is otherwise the same. *Quote approved* or *quote declined* after the same quote is a decision point. Keep it as a branch on this timeline, with the condition that selects each outcome.
- **Divergent journey: its own timeline.** The actor makes a different choice before the work starts, and what follows differs from then on: other steps, other things to see, often another role. A walk-in repair and a repair booked online with a courier pickup are two journeys. Write each as its own timeline with its own retelling.

Test: "Does this branch start a different story, or does it decide how this story ends?" A different story gets a timeline. A different ending is a branch.

Do not split further than that: taking in a repair, looking it up and correcting its details are one story, not three.

## A hand-over from an outside party

When an outside party, such as a payment provider, a courier or a supplier, acts in the story, its hand-over is one moment on the timeline: one fact in the business's own words, such as *payment confirmed* or *part delivered*. The story continues with the business's own next step straight after it.

- Record what the business learned at the hand-over. Do not record the outside party's internal steps, because the business does not own their meaning.
- In the retelling, the hand-over is one sentence: "The payment provider reports the payment to the workshop."
- Several steps of the outside party in a row belong to that party's own story. Leave them out of this timeline, or give them a timeline of their own when the business also has to understand that work.
- Ask the hand-over failure questions of the sweep (refusal, no answer, a late answer, two answers) at this one moment.
