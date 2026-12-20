<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/event-log-hygiene.md -->
# Event-log hygiene

An event log that fills with ticks, triggers and repeats makes every rebuild process noise forever, grows storage without the product doing more and hides real changes among restatements. The log holds domain facts only. Names are illustrative: a training provider syncs attendees from a CRM and counts enrolled seats.

## What is not a fact

A fact is something that happened in the domain and that the domain would still care about after the process that noticed it is gone. Report these when they are appended as events:

- **Ticks and heartbeats:** "still alive", "checked again", "retried", or anything recorded because time passed or a loop came round.
- **Trigger signals:** an event appended only so that a reaction does something. Names such as `…Requested`, `…Started`, `…Skipped`, `…Deferred` or `…Concluded`, used as triggers, describe work being asked for or the act of looking, not the world. Ask whether the request is itself an outcome before reporting it.
- **"When did we last look":** a freshness timestamp belongs in a read model, a metric or job state. Deriving it from the last recorded event makes it mean "the last time anything was recorded".
- **Telemetry:** usage, cost or latency, unless the figure is itself a business fact such as a billable amount.
- **Non-answers:** `Pending`, "could not decide", "nothing was judged". The previous fact stands; a later attempt answers.
- **Retry policy:** how often something was tried and when to try again belongs to the retrying process.

Progress that is not a fact is never appended; it stays with what already owns it. Redelivery and retry of a failed reaction belong to the reaction's observer (`cratis-chronicle-react-to-fact`, profile `cratis/application`). Provider work before commit belongs inside the command (`cratis-arc-declare-operation`, profile `cratis/application`). Work that is still open is a view over the facts that opened and closed it, not an event per attempt. When the lifecycle itself is a sequence of domain facts, record those facts and nothing between them. Exception: a team that has deliberately chosen Orleans keeps long-running progress in a durable job (`cratis-orleans-jobs`, profile `cratis/engineering/csharp`).

## Repeats from observation commands

An observation command takes input from outside the model's own decisions: a webhook, a poll, a sweep, a retry or a classifier result. The same fact must never be recorded twice in a row on one stream.

- The command compares the observation with what the stream already says and appends nothing when they agree. An observation command that always appends is a defect.
- It compares each fact separately, so a change in one value does not re-record the others.
- It compares against something that cannot lag: the stream's own committed facts or a decision read that reflects them (`cratis-chronicle-protect-decision`, profile `cratis/application`). A materialized view trails the log, so a comparison against it is bypassed while the view is rebuilding or behind. A stale comparison may cost one extra event; it must never drop a change.
- Expect two specifications per observation command: the same observation twice appends nothing, and a changed observation appends exactly the changed fact.

## Change names that do not change

`…Changed` promises that something changed. Report it when it can be appended with nothing changed, and report `…Observed` appended on every sighting. A broad `…DetailsChanged` that restates several values should be one event per fact, such as `AttendeeEmailChanged` and `AttendeePhoneChanged`, so one change records one event and consumers subscribe to the facts they need. A name alone is still only a question; Screenplay's `SMELL001` raises it without deciding it.

## Counters need clean transitions

Increment, decrement and count mappings know the event, not the item's previous state. An "enrolled" event for an attendee already enrolled, or a "cancelled" event for one already cancelled, drifts the counter permanently, and every rebuild reproduces the drift. The command that appends a lifecycle event must refuse a non-transition and append nothing (`cratis-chronicle-project-view`, profile `cratis/application`). To check, fold one stream's events with the counter's mapping and compare the result with the state it is meant to summarize; any difference means the events are not clean transitions.

## Measure the log

With read access to a store, start from metadata over a bounded range and read payloads only where the owner explicitly approved it:

- Set an event-volume budget from the product's real activity, in events per entity lifecycle and per day. A sustained rate far above it is a defect to find, not load to provision for.
- Get metadata-only evidence from `cratis screenplay conform-namespace <model root> --max-events <count>`: it reports appended counts per command and reactor without reading payloads. A count far above the budget is a lead.
- To confirm a lead, get the owner's explicit approval to read payloads for one event source they name, then run `cratis chronicle events get --event-source-id <id> --from <number> -o json`. `events get` fetches payloads in every output format, `-o plain` included. Take `<number>` from `cratis chronicle events tail --event-source-id <id>` minus the number of events wanted; `--to` shortens the output, not the read. Find identical consecutive events of the same type: the same payload, ignoring sequence number and occurrence time. Payloads can hold personal data, so keep them out of the report. A pair is a lead, not a finding: confirm which command appended both before naming an observation command that lacks a comparison.
- For a drifting counter, fold that stream's events by hand and compare the result with `cratis chronicle read-models get <read-model> <key>`.
- Per entity, compare the measured events per lifecycle with the modeled facts. The difference is almost always non-facts.
- `cratis chronicle events tail` gives the highest used sequence number, not a count of events: the sequence can have gaps. Compare tails sampled at the start and end of a period only as an upper bound on its volume.
