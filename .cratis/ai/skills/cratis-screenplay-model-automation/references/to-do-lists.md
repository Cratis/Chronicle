<!-- cratis-ai-managed: skills/cratis-screenplay-model-automation/references/to-do-lists.md -->
# Model a process over time as a to-do list

## Contents

- The shape
- Rules for the list
- Rules for the automation
- Waits, approvals and deadlines
- When a second automation is redundant
- Translation needs no to-do list
- Example: a to-do list an automation drains
- What the example proves

A process that runs over time is modeled as facts, reactions and a to-do list. It is not modeled as a `workflow` or a `statemachine` unless the owner chose those constructs or a construct requires one; `SKILL.md` names those cases under "Choose the mechanism". The method is in `cratis-modeling-design-event-model` under "Process over time". This file is the Screenplay form.

## The shape

A to-do list holds work that stays pending over time: a wait, an approval, a deadline, a retry or per-item work. An automation that finishes in one step from its trigger needs no list. For pending work, model four things:

1. **An opening fact.** The fact that creates the work, such as `CoursePassed`.
2. **A to-do read model.** A projection adds one item `from` the opening fact and takes it out with `remove with` for every fact that ends the work.
3. **A reaction** in a `slice Automation` that follows the opening fact and `invokes` a command.
4. **A command that rechecks.** The command reads the pending item, decides from current state and produces the closing fact.

The list only nominates work. An item can be closed between the fact and the reaction, and the same fact can be delivered again, so the command decides every time.

## Rules for the list

- **Membership is the state.** An item in the list is pending. Do not add a status field to the item. A consumer that needs history or a status reads a different read model over the same facts; that status is display only and never decides whether a command is allowed.
- **Name every opening and closing fact.** Several facts can open an item, and several can close it: completion, cancellation, withdrawal and a recorded expiry. A closing fact that nothing produces leaves the item open for ever.
- **Opening and closing keys address the same item.** Key the item by the identity of the work. When one entity can owe several independent jobs, the entity's id alone does not identify one job.
- **Map every field.** For each field of the item, state the fact property or key it comes from, its type and whether it is one value or a list. A field the model cannot map is a recorded gap with the intended behavior, never an invented mapping. The same holds for every input of the invoked command.
- **Give the list a keyed query** so a specification can assert the item is present, and a list query for the screen that shows open work.
- **Specify the list as a story:** an opened item, a closed item, and a fact that must not open one.

## Rules for the automation

- **The command rechecks current state.** Declare `command reads protected` at the application root and let the command `reads` the to-do read model by its identifier. A missing item refuses the command with a validation rejection before it produces anything. Add `require` conditions over the item for rules beyond presence. Which read models a protected read admits: `cratis-screenplay-declare-slice`.
- **A missing item or target is a recorded outcome, never a silent skip.** The default is a refusal branch that `produces` a fact carrying `$refusal.message`, so a person can see what was refused and act. The one exception is an item that is already closed: handle that refusal with `acknowledge`, as the example does, because nothing is owed.
- **Acknowledge a validation refusal only when the missing item is the only one possible.** `on refused by validation` matches every validation refusal of the command, not only the missing item. Use it with `acknowledge` only after checking that the invoked command can refuse with validation for no other reason: no property rule, concept rule, `require` or `validate` body, no input that request validation can reject, and a read key that always comes from the item's own fact. If you cannot show that, do not acknowledge: use the default branch that records `$refusal.message`, or leave the refusal unhandled so a real error stops the reaction and stays visible.
- **A named constraint absorbs a repeat only when the constraint is what refuses it.** `on refused by constraint <Name>` with `acknowledge` fits a command that does not read the list and relies on a uniqueness constraint over the closing fact. A missing item refuses the command before any constraint is checked, so it never selects that branch.
- **Never use a bare `on refused`** to swallow a refusal you did not plan for. It matches every validation and constraint refusal.
- **Per-item work needs a fact per item.** A list path in a mapping never fans out, and a reaction cannot iterate. Record one fact per item where the items are decided, so that each fact opens its own to-do item. The only construct that iterates a collection is a workflow `foreach`; use it when the iteration itself must be stated in the model, and otherwise record the gap.
- **The pending item is not a claim.** Two deliveries can both find the item open. The command's protected read or constraint keeps the second decision from being recorded; it does not stop a second external call. For an effect outside the application, see [external effects](external-effects.md).

## Waits, approvals and deadlines

A wait is an open to-do item. Nothing in the model sleeps.

| The process waits for | Model |
| --- | --- |
| A person's approval or answer | The item appears on that person's screen through the list query. The screen issues the approving or rejecting command, and each resulting fact closes the item. |
| A fact from elsewhere | The item stays open until that fact is recorded; the projection removes it with that fact. The next step is a reaction to the same fact. |
| A deadline | A clock reaction (`every` or `at`) is the schedule. A command records the expiry as a fact, the fact closes the item, and the next step reacts to it. |
| A retry | The item is still open, so the work is still owed. A clock reaction retries the open items; the command's recheck makes a repeat harmless. |

A clock trigger carries no values, so it cannot address one item, and a reaction has no construct that iterates the items of a read model. Declare the clock reaction with its schedule and a `description` of the sweep, as the example does. That records intent only. The sweep that visits each open item is code: `cratis-chronicle-react-to-fact`. State in the verdict that the model does not prove the sweep.

Specify the timeout path for every wait: what is recorded when nothing arrives in time. A wait with no timeout path can stay open for ever.

## When a second automation is redundant

Add a second automation only when a second decision exists. For a proposed follow-up automation ask:

- What does our side still decide or perform?
- Which outcome disappears if the automation is removed?

When the follow-up fact has the same identity as the first, adds no field, checks no rule and makes no choice, it restates the first fact under another name. Remove the automation, its list and its fact, and project the view from the first fact. A fact named `...Synced` is the usual sign.

Equal payloads alone do not prove the stage is redundant. Keep it when it adds a local obligation or an effect, such as notifying a member.

## Translation needs no to-do list

An outside record or another application's public event must not drive a local decision directly. Translate it first in a `Translate` slice; `cratis-screenplay-model-translation` decides whether that is a capture or a reaction. The translation appends its private fact and nothing closes it, so do not give it a pending view that its own private fact removes.

A to-do list starts after translation, and only when a local decision or effect remains. Its opening fact is the private fact, never the outside record.

## Example: a to-do list an automation drains

`CoursePassed` opens the item. `CertificateSent` or `EnrolmentWithdrawn` closes it. The reaction hands over to `SendCertificate`, which reads the pending item and is refused when it is gone. `SendCertificate` has no property rule, concept rule, `require` or `validate` body, and its key comes from the item's own fact, so the missing item is its only validation refusal and the reaction may acknowledge it. The identifiers are illustrative.

```play
command reads protected

concept EnrolmentId : Uuid

module Certification
  feature Certificates
    slice StateChange RecordCompletion
      command RecordCompletion
        enrolmentId EnrolmentId identifier
        produces CoursePassed
          for enrolmentId
      event CoursePassed
      screen RecordCompletion
        action RecordCompletion for screen

    slice StateChange WithdrawEnrolment
      command WithdrawEnrolment
        enrolmentId EnrolmentId identifier
        produces EnrolmentWithdrawn
          for enrolmentId
      event EnrolmentWithdrawn
      screen WithdrawEnrolment
        action WithdrawEnrolment for screen

    slice StateChange SendCertificate
      command SendCertificate
        enrolmentId EnrolmentId identifier
        reads PendingCertificate by enrolmentId
        produces CertificateSent
          for enrolmentId
      event CertificateSent
      specification SendingAPendingCertificate
        given CoursePassed
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        when SendCertificate
          enrolmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        then CertificateSent
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
      specification RefusingAClosedItem
        given CoursePassed
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        given EnrolmentWithdrawn
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        when SendCertificate
          enrolmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        then error

    slice StateView CertificatesToSend
      readmodel PendingCertificate
        enrolmentId EnrolmentId
      query PendingCertificateById => PendingCertificate optional
        by enrolmentId EnrolmentId
      projection CertificatesToSend => PendingCertificate
        from CoursePassed
          enrolmentId = $eventSourceId
        remove with CertificateSent
        remove with EnrolmentWithdrawn
      specification OpeningAnItem
        given CoursePassed
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        then query PendingCertificateById
          arguments
            enrolmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
          result
            enrolmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
      specification ClosingAnItem
        given CoursePassed
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        when append CertificateSent
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        then no readmodel PendingCertificate for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"

    slice Automation SendCertificates
      reaction CertificateSender
        when CoursePassed
          invokes SendCertificate
            enrolmentId = $eventSourceId
            on refused by validation
              acknowledge
      specification SendingAfterAPass
        when append CoursePassed
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        then invokes SendCertificate
          enrolmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
      specification AcknowledgingAClosedItem
        given CoursePassed
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        given EnrolmentWithdrawn
          for "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        when redelivered CoursePassed to CertificateSender
        then invokes SendCertificate
          enrolmentId = "0d3b9e2a-6c4f-4f1e-8b7a-5e2d1c3b4a01"
        then no events
      reaction CertificateRetrySweep
        description "Retries certificates still pending after a day. Each retry invokes SendCertificate for one pending enrolment."
        every 1 day
```

## What the example proves

- **Proven by its specifications:** the item opens and closes, the command produces `CertificateSent` for a pending item and is refused for a closed one, `CoursePassed` hands over to `SendCertificate`, and a redelivery for a closed item is acknowledged with no new fact.
- **Not proven:** that a certificate reaches the person once, or that the retry sweep runs. `CertificateRetrySweep` has no effects, so it records intent only.
- **Check the target.** `command reads protected`, refusal branches and `then invokes` each select a later executable model version. Confirm that the target admits them: [what Stage admits](stage-subset.md).
- The two commands a person issues have a screen each, because a command without an issuer is a warning.
