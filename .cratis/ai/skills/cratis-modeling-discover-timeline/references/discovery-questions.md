<!-- cratis-ai-managed: skills/cratis-modeling-discover-timeline/references/discovery-questions.md -->
# Questions for a missing decision

Choose the question whose answer would change the timeline. Use values from the instance under discussion, and skip questions the owner has already answered. Names are illustrative (a bike repair shop).

| Missing decision | Ask the owner |
|---|---|
| Start or end | What prompted this particular request? What did someone see or receive that told them the work was done? |
| Predecessor | What had to be true before this step? If the earlier step had never happened, could this one still have succeeded? |
| Actor or owner | Who asked, or what triggered the work? Who decides whether the request succeeds? Whose history gains a fact on success? |
| Source of a key or value | How did you know which repair this was? Which values came with the request, which were known already, and which were assigned or calculated? What tied what you saw on screen to that repair? |
| Time or order | Did these two things have to happen in that order, or did you just notice them in that order? What would change if they overlapped? |
| Refusal | Can you recall a request that was turned down? What made the difference? What did the caller learn, and did anything change? Could a request succeed without changing anything? |
| Disputed handoff | What could the next person see, how did they know which instance it was, and what would they have done if that information had not arrived? Sending something does not prove it arrived. |
| Unobserved branch | You said "usually". When does the other path apply? If nobody has seen it, who can decide what should happen? |
| Waiting | What happens if nobody responds? After how long, exactly, and who notices? |
| Correction | When a recorded value turns out to be wrong, how is it put right, and who must be told? |

**What a contrasting answer changes.** Suppose the owner says, "If the customer declines the quote, we don't repair the bike; they collect it and pay the inspection fee." Keep Mia's approved repair as the main path. Add a branch for the same quote declined: record *quote declined*, then *bike collected*, with no *repair completed*. Copy the inspection fee exactly as stated and note its source. If the owner only remembers that customers sometimes left without a repair, report that observation. Whether a fee was charged stays an open question for the owner.

## Which question fits which step

Before you ask, name what the answer could change on the timeline. If the honest answer is "nothing", drop the question. Ask about a consequence on the action that causes it, never on the screen that shows the outcome afterwards.

| The step in front of the owner | Ask | Never ask here |
|---|---|---|
| An action that changes something (take in a bike, approve a quote) | "Who does this, and who must not?" and "What happens next?" | The rule, example and data questions, unless a row below also applies. |
| An action that can be turned down or can end in more than one way | The rule: "When must this be turned down, and what does the person learn then?" An example: "Give me one real case that went through and one that did not." | Rule and example questions on an action that always succeeds, or on Back, Close or Print. |
| An input the person fills in | The data: "Which of these did you type in, which were known already, and which are needed later, and where?" | Data questions on a value the screen only shows, such as a repair number or a total. |
| A read-only screen, or a confirmation such as "Repair booked" | Only "Where does this come from?" and "What happens next?" | Who, rule, example and data questions. |
| A step with a date, a deadline, a wait or a repetition | The time and waiting questions in the table above | Time questions on a step that has none of these. |

"Who sees which rows of this list?" asks where a view comes from. It is not the "who must not" question, which belongs to actions.

Word each question in the business's own words for that step ("What happens when the mechanic sends the quote?"). Do not use modeling terms such as command, event or read model.

## Pacing a round of questions

A round is one pass through the story from its first step to its last, in story order, sent to the owner as one batch. Do not jump back: a question about an earlier step waits for the next round.

- **At most two questions per step in a round**, the two whose answers would change the timeline most. When you are walking screens, the step is the screen. A third question waits for the next round.
- **Every action gets "What happens next?"**, directly after its own question: "What does the person see, what else starts, and who is told?" The answer names the next step, so the round always has somewhere to go.
- **First round: the main path.** Ask what happens, which data and what comes next. Keep rule, example and time questions for the second round, and ask them only on the steps where the first round showed a refusal, a branch or a wait.
- **Ask where the story ends, then ask again on the last step.** "What does the person do after this? What happens a day later? Who takes over from here?" Repeat the question on every new step an answer names. Stop when the owner says nothing follows, or puts what follows in another story; record that answer as the ending.
- **A later round starts at the first step that still has an open question.** Do not repeat a question the owner has answered.

**What an answer changes.** A "what happens next" answer becomes the next step. A data answer becomes the values on that step, each with its source. A rule or example answer becomes a refusal or a branch that carries the owner's example values. A "where does this come from" answer becomes a view and the facts behind it. When an answer contradicts the timeline, show the owner both statements and ask which holds. Do not change the timeline silently.
