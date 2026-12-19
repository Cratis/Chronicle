<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/model-findings.md -->
# Model findings

Names are illustrative: a training provider registers attendees, enrolls them on courses and sends a welcome email.

## What does the fact tell its consumers?

**Registration or correction?** If `AttendeeUpdated` is the only clue, ask how a consumer tells a new registration from a spelling correction. If it must compare snapshots or guess from the changed properties before sending a welcome, it can welcome someone after a correction. Identify the business act and record the values that explain it (`cratis-modeling-design-event-model`). A correction may concern a single property; the suffix alone proves nothing.

**Request or result?** If recording `RegisterAttendee` makes the Attendees list show an attendee even when registration is refused, the list counts requests as successes. Record `AttendeeRegistered` on acceptance (`cratis-chronicle-record-event`, profile `cratis/application`). Receipt of a request is itself a fact only when receipt, not registration, is the outcome.

**Display total or business value?** If a separate "attendee count changed" fact exists only for a count already derivable from registrations, the two counts can disagree. Derive the total in the view (`cratis-chronicle-project-view`, profile `cratis/application`). Keep a price actually agreed or a measurement actually taken as a fact: recalculating it later is not evidence of what the parties agreed or observed.

**Fact data or entity copy?** Serializing the whole attendee on each edit leaves readers guessing which change mattered. If an `AttendeeId` property merely repeats the event source the fact was appended to, a mismatch leaves readers choosing between ids. Record the values that explain the fact and take this history's identity from the event context (`cratis-chronicle-record-event`, profile `cratis/application`). Keep another party's identifier when the relationship is part of the fact.

**Unread or duplicated payload?** A property that nothing reads, or an event whose property set matches an event produced by a different command, is a question, not a defect: ask which consumer needs the value, or whether the two events record different acts. Screenplay's `find-modeling-smells` surfaces these, together with commands that produce many distinct events and view properties fed by many events.

## Whose history changes?

**Collection mistaken for an instance.** If all attendees are appended to one event source `attendees` solely so they can be listed, a reader cannot select one attendee's history by its event source id. Address each attendee individually (`cratis-chronicle-record-event`, profile `cratis/application`) and project the collection. Sharing Chronicle's event log is normal; sharing the append address is the issue. A group that makes a collective decision may have its own history.

**Reference mistaken for a destination.** An enrollment fact carrying `AttendeeId` can feed several views, but it has not also been appended to the attendee's history. If a per-attendee enrollment limit relies only on facts addressed to the attendee, that decision misses the enrollment. Guard each decision on the histories it reads (`cratis-chronicle-protect-decision`, profile `cratis/application`), and commit separately addressed facts in one atomic batch when both must succeed together. A batch alone does not guard a read; extra views alone do not require extra facts.

## Can the slice deliver the promised result?

**Missing value origin.** Suppose the Attendees list promises a registration date, but no input, trusted context, prior fact or agreed derivation supplies it. Substituting the append time silently chooses a meaning. Ask whether the reader needs the occurrence time or a business date, trace its producer and mapping (`cratis-modeling-design-event-model`), or leave the date unresolved. In Screenplay, `screenplay lineage` or `trace-lineage` shows where the value comes from, and `--check field-origins` flags view fields nothing supplies. An input needed only to refuse a command need not appear in its event.

**Observation mistaken for follow-up.** If seeing the attendee in an external CRM counts as proof that the provider sent a welcome, a delivery failure disappears from the model. Distinguish inbound translation from local automation (`cratis-modeling-design-event-model`): `CrmContactSeen` establishes observation; a welcome request is a separate outcome, and neither is evidence of delivery.

**Whose decision do these cases test?** Different registration refusals can belong together. If correction cases require a different actor and intent, ask whether combining them grants registration rights to someone permitted only to correct spelling. Split for that consequence, not for the number of cases.

**One promise, independent requests.** If one click issues two sequential commands for an all-or-nothing decision, refusal of the second can leave the first committed. Model one decision with one commit for its facts (`cratis-modeling-design-event-model`), or describe the partial outcomes if the owner intends two decisions. Several actions on a screen, or alternatives that select only one command, do not imply partial execution. In Screenplay, bind the selected action (`cratis-screenplay-model-interaction`).

## Who may do this, and who may not?

Persona descriptions and "cannot" statements are intent. Only a gate on the path refuses a caller, and only a specification that ends in a denial shows that it does.

**Promise without a gate.** The owner says a trainer cannot register attendees, but `RegisterAttendee` carries no gate on itself, its feature or its module. Anyone who reaches the command can register. Ask which policy states the rule, declare it (`cratis-screenplay-declare-slice`) and add a specification in which the trainer is denied (`cratis-screenplay-specify-outcome`). A command attributed to a generic "user" has the same problem one step earlier: nobody has decided who the caller is.

**Inherited gate never exercised.** A policy on the Enrollment feature protects every command and query below it, including ones added later. If only one of them has a denial case, nothing shows that the others are refused. Expect one denial case per protected command and query; Screenplay's `find-specification-obligations` lists the unmet ones. A gate that several operations share belongs on the feature or module, so new operations inherit it.

**Caller chooses whose data to see.** If the "my enrollments" query takes an attendee id that the caller supplies and no gate compares it with the caller, any signed-in attendee reads another's enrollments. Whose rows a caller sees belongs to the query and its gate, never to a filter the screen fills in. A claim can only match a text, UUID, date or date-time value; a gate that compares a claim with a number or a Boolean never lets anyone in, so check the type of the compared property (`cratis-stage-render-slice` (profile `cratis/stage`) lists what a rendered gate accepts).

**Public by accident.** An operation with no gate states no access requirement; an operation gated by an anonymous policy is declared public. Ask the owner to name every public operation. Report an anonymous gate on anything the owner did not name, and report a missing gate on anything that is not meant to be public.

**Automation that is refused.** A reaction that invokes a gated command has no caller unless it declares the system identity it runs as, so the command is denied and the follow-up never happens. A command whose only gate is an anonymous policy is the exception: it needs no caller. Ask whether the automated path is trusted; if so the reaction states its identity and roles (`cratis-screenplay-model-automation`, profile `cratis/screenplay`), and the decision is recorded. Screenplay warns about an undeclared identity once per invocation: `PLAY0557` when the invocation has an authorization refusal branch (in a specification that branch then always runs), otherwise `PLAY0648`.

**Role nobody can use, operation nobody can reach.** A persona whose policies gate nothing, or an operation every persona is denied, is a finding. A read-only persona is legitimate when it can open at least one view. Screenplay's `personas` completeness check reports both (`PLAY0574`, `PLAY0575`).
