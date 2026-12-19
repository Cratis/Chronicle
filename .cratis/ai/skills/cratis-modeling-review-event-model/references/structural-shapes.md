<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/structural-shapes.md -->
# Structural shapes

A shape is a count that crosses a rough threshold in how screens, commands, facts, views and specifications connect. Check the shapes once, after the model questions, when the whole examined part is visible: they compare elements with their neighbors, so one slice alone cannot show them. Names are illustrative: a training provider registers attendees and enrolls them on courses.

Only the first shape is a finding on the count alone. The others are leads: read the facts, properties and cases involved, and drop the lead silently when the domain explains the count. The shape names are reviewer shorthand. Never put them in a report; describe the concern in plain terms and ask the question given.

| Shape (shorthand) | Count | Standing | Question for the owner |
| --- | --- | --- | --- |
| Bed | One submission issues more than one command | Always a finding | "Sending this form does more than one thing. Is that one decision that succeeds or fails as a whole, or separate actions the person chooses between?" |
| Left chair | One command records more than two distinct facts | Lead | "When this succeeds, do all of these always happen together, or could some happen without the others?" |
| Right chair | One view is built from more than three distinct facts | Lead | "Does this answer one question for the person, or several bundled together?" |
| Shelf | One slice has far more specifications than its neighbors on the same timeline | Lead | "This step has many more cases than the ones around it. Is it really doing more, or covering something that should be its own step?" |
| Shared fact | Two entities each treat one fact as part of their own history | Finding when either entity decides on it | "Which of the two does this belong to, and what must the other one know about it?" |

## Bed: one submission, several commands

Count commands per submission, not per screen. A screen that offers several separate actions, or alternatives of which the person selects one, is sound: each action is one decision. A single submit that issues two commands hides a choice, or splits one decision across two commits, so the second can be refused after the first is recorded. Report it every time, as the model finding "One promise, independent requests". The correction is one command for one decision, or the partial outcomes stated as intended (`cratis-modeling-design-event-model`).

## Left chair: one command, many facts

More than two distinct facts from one command can be one outcome told in several facts, or two decisions sharing a button. Ask whether any of the facts could happen without the others. If one can, the command combines decisions and its refusals and rights combine with it. If they always occur together, the count is justified; say so and move on. In a Screenplay model, `find-modeling-smells` with `eventFanOutThreshold` set to 2 lists every such command as `SMELL004`.

## Right chair: one view, many facts

More than three distinct facts feeding one view can be one coherent picture or several questions on one screen. Ask whether every property shown belongs to the one thing the person is checking. If the view serves two readers or two decisions, a change made for one rebuilds the view for both. Count the distinct facts per view by hand: `SMELL005` counts facts per view property, not per view, so a view of many narrow properties passes it.

## Shelf: one slice, many more specifications

Compare a slice's specification count with the typical count on the same timeline; there is no fixed number. Read what the extra cases cover before asking. Cases that need a different actor or intent point at a second slice, which is the model finding "Whose decision do these cases test?". Cases that exercise one rule with more boundary values are a slice that is simply harder.

## Shared fact: one fact, two histories

A fact is appended to one history. Carrying another entity's identifier, or feeding several views, does not make it shared. The coupling is real when two entities each need the fact as part of their own history: both lifecycles read it, or a rule in each decides on it. Then one team's change to the fact changes the other entity's behavior, and a decision that reads only its own history misses a fact appended elsewhere. Report it as coupling, with the two decisions that read it. A fact that seems to belong to two entities is usually a naming or boundary mistake: ask which entity the fact is about, and whether the other needs a fact of its own or only a view. When a decision already relies on it, also report the model finding "Reference mistaken for a destination".
