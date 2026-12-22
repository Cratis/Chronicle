<!-- cratis-ai-managed: skills/cratis-screenplay-model-automation/references/statemachines-and-workflows.md -->
# Model entity state and durable work separately

A process over time defaults to facts, reactions and a [to-do list](to-do-lists.md). Read this file when the owner deliberately models a state machine or workflow, or a construct requires one: an `answers later` ability (workflow action only), an ability call the Stage Host must run (workflow action or state entry), or a `foreach` over a collection.

A top-level state machine holds the state of one entity; its `follows` read model's key is the subject identity. A top-level workflow carries a process across several steps, including a time or human wait. The `for` read model's key identifies the subject; one run of that workflow can be active per subject.

These excerpts assume a keyed `Invoice` read model, `InvoiceRegistered`, `InvoiceSent` and `InvoicePaid` facts on the invoice stream, `NotifyPaid`, `WriteOff` and `OfferPlan` commands, and a `Controller` persona. Supply every required fixture property in the actual model.

```play excerpt
statemachine InvoiceLifecycle
  follows Invoice
  state Draft initial
    on InvoiceSent -> Sent
  state Sent final

  specification SendingMovesToSent
    given InvoiceRegistered
      for "9c858901-8a57-4791-81fe-4c455b099bc9"
    when append InvoiceSent
      for "9c858901-8a57-4791-81fe-4c455b099bc9"
    then is Sent
```

```play excerpt
workflow Collect
  for Invoice
  trigger Sent on InvoiceSent
    -> Await
  wait Await for InvoicePaid expires after 7 days
    resumed -> Receipt
    expired -> Review
  approval Review by Controller expires after 1 day
    approved -> Write
    rejected -> Plan
    expired -> Plan
  action Receipt invokes NotifyPaid
  action Write invokes WriteOff
  action Plan invokes OfferPlan

  specification TheRunWaits
    given InvoiceRegistered
      for "9c858901-8a57-4791-81fe-4c455b099bc9"
    when append InvoiceSent
      for "9c858901-8a57-4791-81fe-4c455b099bc9"
    then waits at Await

  specification DeadlineSendsToReview
    given InvoiceRegistered
      for "9c858901-8a57-4791-81fe-4c455b099bc9"
    when append InvoiceSent
      for "9c858901-8a57-4791-81fe-4c455b099bc9"
    outcome Await expired
    then waits at Review
```

The language binds state transitions, workflow node outlets and subject identity. The reference runner compares transitions, suspensions and command invocations; `outcome` supplies a simulated wait or approval result, not elapsed time or a real response. For the deployed target separately prove its admission, storage, deadlines, approval authorization and command effects. Stage runtime approval support does not imply the Stage-rendered application exposes an approval surface; report an unsupported construct as a gap.

## Workflow compute and binding limits

A `compute <Name>` node declares its `returns` fields and either a single `next` outlet or at least two named outlets. It binds with the `WorkflowCompute` role, context and result versions both at 1, and the `pure` capability. To execute the body in reference specs, supply a body provider and a resolved, content-verified attachment. Without a provider, specs use the stated `outcome <Node> <outlet>` or the single `next` outlet.

`approval ... via <System>.<Ability>` and a `decide` that reads an ability or compute node result are authoring-only: both refuse executable binding (`PLAY0268`).
