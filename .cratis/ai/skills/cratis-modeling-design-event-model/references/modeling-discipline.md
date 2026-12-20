<!-- cratis-ai-managed: skills/cratis-modeling-design-event-model/references/modeling-discipline.md -->
# Modeling discipline

## Contents

- Who asks, and in what order
- Where every value starts
- Views and derived conditions
- Changing a model that exists
- Do not cut corners

Twelve rules the default path assumes. Each gives one default; an exception applies only where it is named. The support-desk names are illustrative.

## Who asks, and in what order

**1. One issuer per command.** Every command is issued from one named place: one screen action a person uses, or one automation. A command nothing issues is dead. When a second issuer appears, treat it as a second command with its own name, because a different caller usually means different inputs, a different authorization or a different refusal.

Exception: the second place asks for exactly the same thing, with the same inputs, rule and refusal messages (a row action on the open-tickets list and a button on the ticket's detail page; an automation that opens a ticket the same way an agent does). That stays one command, and each place gets its own row in the entry-path table with its caller and identity.

**2. Something to decide from comes before every command.** A flow starts where a person sees something (a screen showing a view, or a blank creation form) or where an automation is triggered. Between two commands in a flow there is always a view the actor reads to decide, or an automation that reacts to the first command's fact. Two commands back to back mean one of two things: the second outcome always follows the first decision, so it is a second fact of that one command; or a view or an automation is missing, so add its slice.

A screen that shows existing data before the person acts reads a view. Only a blank creation form needs none. A field a screen shows never comes from the command that screen submits.

**3. Story order, never type order.** Write the slice list, the timeline and the hand-over in the order the story happens: the screen, command and fact of one decision, then the view that fact feeds, then the next decision. Never list all facts, then all commands, then all views, and never collect the views at the end: a view belongs right after the fact that first feeds it. Group by type only to count or review what exists.

## Where every value starts

**4. Trusted context is an input.** The current time, the acting caller and the tenant reach a decision from the command's trusted context: the time the command was received, the authenticated caller and the tenant the request runs for. List each one a rule uses in the value trace next to the typed inputs, with "context" as its origin. A decision never reads the wall clock, and the caller never types their own identity, tenant or the current time into a form. A specification sets the clock and the caller in its given.

Exception: a business date someone chooses (a due date, an appointment) is a typed input, not context.

**5. "Generated" means "starts here".** Mark a value as starting in a slice only where it really originates: typed by the caller, a fresh identifier, taken from trusted context, or computed by the view's projection or reducer (a count, a total). Everywhere else the value is carried from a named source: the view on the screen, a command input, a field of a contributing fact, or decision state. "Generated" never means "unknown". A value whose origin nobody can name is a hole for step 8 of the default path: record the open question, and never label it generated or give it a default to make the trace close.

**6. Concrete over generic.** Model the real case with the names the business uses: `TicketEscalated` with the reason the agent gave, not `TicketUpdated` or `RecordChanged` with a type field. Use real values in examples ("Printer offline", not "Title 1"). Generalize only when the owner names two real cases that share the rule.

Exception: when the product itself is the generic thing (a form builder, a rules engine), the generic concept is the real case.

## Views and derived conditions

**7. One view per screen component.** A component is an area a person would point at and name as one thing: a list, a summary card, a count tile. Each component reads one view, and a screen with a list and a count tile reads two. Most screens have one component, so do not force a split. A homogeneous list is one component, however many kinds of fact change its rows.

Exception: when values in two components must agree with each other at every moment (a list and the total beneath it), project them into one view and read it once, because separate views advance independently.

Build a view from the fields its component shows, never from the screen's title: write the fields down, then name for each the fact that supplies it or the calculation the projection makes. When more than three kinds of fact feed one view, check it field by field. Remove a contributing fact no field uses. If the fields belong to two things a person would name separately (a ticket's details and the team's open-ticket count), make two views. If one field really needs the whole lifecycle (a row's status), keep the view and note which field needs it and why.

**8. A condition someone acts on gets its own fact.** For a derived condition ("the ticket is overdue", "the order is ready to ship"), ask who acts on it. When a person, an automation or another system reacts to it, record it as its own fact, named as the business names it, by an automation that works from a to-do list of candidates and a command that rechecks current state. When it is only displayed, derive it in the view and add no fact.

Fold several causes into one such fact only when they mean the same outcome to the business (released, returned and repaired all make a copy available again). Keep causes the business tells apart as separate facts (reserved, lost, withdrawn), even when the view then draws on more of them.

## Changing a model that exists

**9. Feedback does not bend the rules.** Classify each comment before changing anything:

| The comment is about | Do |
| --- | --- |
| Wording, a label or a message | Edit it in place |
| One field added, removed or renamed | Edit in place, and follow the field through every command, fact, view and screen that carries it |
| A value or message of a rule the command already has | Edit the rule and its examples in place |
| A new step, page, decision or thing a person enters | Design a new slice by the full default path, placed in the story right after the slice it follows |
| No result named, or two comments that contradict | Ask the owner, offering the options; do not pick a winner |

Read the slice the comment names, then its neighbours: if a slice already does what the comment asks, point to it instead of adding a duplicate. When a comment asks for both an edit and a new step, the step is a new slice and the rest stays where it was. A total or status a new screen shows is a field of its view, never typed into or computed on the screen. Report which slices are new.

**10. "The next slice" is derived, not asked for.** When the user asks for the next slice without naming it, take the first unaddressed affordance in story order: a screen action that leads nowhere, a fact nothing consumes, a to-do item nothing closes, a state with no way out in the transition table. Choose it without stopping to ask which one; a wrong guess is cheap to correct. Design it by the default path, and report which slice was chosen and why. A new screen matches its sibling screens in layout, naming and field labels. Step 7 of the default path still applies: the choice needs no question, but the slice's examples need the owner's agreement.

**11. Walk the impact before changing a feature.** List every slice the feature needs, in the order it runs, and mark each one **existing** (used as it is), **changed** (say what changes) or **new** (a proposal, sketched with its screen, command, facts and view). Write each step as: what the actor sees and does → what is recorded → what becomes visible or is triggered.

Start at the slice where the change lands. Follow it downstream to every fact that would carry the new value and every view, automation and screen those facts feed; follow it upstream to where the value has to come from. Leave out unchanged slices nobody needs in order to follow the feature. State only rules the owner agreed; a gap the walk reveals is an open question, not a rule. More than about twenty slices means several features: say so and walk the first. The walk changes nothing. The owner agrees to it before any slice is edited.

## Do not cut corners

**12. Complete every step for every slice.** A correct model is the point of this work, not optional scope. When a rule needs more slices, more views or more questions than expected, do the larger version. Cost and effort are never a reason to drop a view a screen needs, leave a refusal or a transition-table cell blank, merge a translation into the automation that reacts to it, or mark a missing origin as accepted. The thought "this needs three more slices, so simplify" is the signal to do the larger version. A real trade-off of scope belongs to the owner: name it and what it costs, and let them decide.
