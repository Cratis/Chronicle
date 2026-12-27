<!-- cratis-ai-managed: skills/cratis-event-model-diagram/references/frame-patterns.md -->
# Event-modeling frame patterns

Read this when choosing the frames for a behavior.

## Behavior patterns

```mermaid
eventmodeling
%% -- State change: RequestPermit --
rf 01 ui PermitScreen
tf 02 cmd RequestPermit
tf 03 evt PermitRequested

%% -- State view: PendingPermits, shown on ApprovalScreen --
tf 04 rmo PendingPermits ->> 03
tf 05 ui ApprovalScreen

%% -- State change that emits two events: ApprovePermit --
tf 06 cmd ApprovePermit
tf 07 evt PermitApproved
tf 08 evt PermitFeeCharged

%% -- Automation: NotifyResident reacts to PermitApproved --
rf 09 evt PermitApproved
tf 10 pcr NotifyResident

%% -- Inbound translation: Payments.PaymentReceived -> RecordPermitPayment -> PermitPaid --
rf 11 evt Payments.PaymentReceived
tf 12 pcr RecordPermitPayment
tf 13 evt PermitPaid

%% -- A second, independent consumer of PendingPermits --
tf 14 ui SupervisorScreen ->> 04

%% -- Passive read model: no screen shows it --
tf 15 rmo PermitStatistics ->> 03 ->> 07

%% -- Automation triggered by several events --
rf 16 evt PermitApproved
rf 17 evt PermitRevoked
tf 18 pcr SyncGateAccess ->> 16 ->> 17

%% -- Scheduled automation --
rf 19 pcr ExpirePermits
tf 20 evt PermitExpired

%% -- Inbound capture from external records --
rf 21 pcr CapturePaymentStatus
tf 22 evt PaymentStatusChanged
```

Expected arrows: 01→02→03→04→05→06, 06→07 and 06→08, 09→10, 11→12→13, 04→14, 03→15 and 07→15, 16→18 and 17→18, 19→20, and 21→22. Frames 19 and 21 have no incoming arrows. In the prose beside the diagram, say that `ExpirePermits` runs every hour and `CapturePaymentStatus` takes changed payment records from the payments API.

- **State change.** Start with `rf ui` for the screen or actor, then `tf cmd` and each event the command emits as consecutive `tf evt` frames in the plain Events lane. Start with `rf cmd` if there is no screen or actor; omit events when the command emits none.
- **State view.** A `tf rmo` that lists the event frames it projects; its first consumer follows as a `tf ui`. A later consumer is a `tf ui` pointing back at the read model with `->>`.
- **Passive read model.** Only the `rmo` line with its sources: there is no user interaction to draw.
- **Event-triggered automation.** For a separate branch, repeat the actual triggering event as `rf evt`, then put the reaction in `tf pcr`. For several events, show explicit fan-in as in frame 18 only when rendering is enough; to pass the language validator, show one event-to-processor branch per event.
- **Clock- or signal-triggered automation.** Start with `rf pcr`; name the real schedule or signal in Markdown prose. Do not turn a clock tick or a named signal into an `evt`.
- **Inbound translation.** For a public event, start with `rf evt` namespaced by the outside source, then `tf pcr` for the adapter. For external records, start with `rf pcr` and describe the record source and how it arrives in prose. Follow with the actual local events.
- **Outbound translation.** Show the private `evt`, the publishing `pcr`, then the public contract `evt`. The diagram shows publication, not delivery.
- **Processor outputs.** Add `tf cmd` only when the processor actually issues a command, then show what that command emits. If the processor emits events directly, follow it with `tf evt` frames in the plain Events lane; do not insert a command.

Classify by vocabulary, not by how the reactor is built: translation carries a fact across a vocabulary boundary (outside into ours, or private into public); a reaction to our own event that does follow-up work in our own vocabulary is automation.

## Cross-module overview

The system overview shows only flows between modules, with every frame namespaced by its module:

```mermaid
eventmodeling
%% -- Permits -> Billing --
rf 01 evt Permits.PermitApproved
tf 02 pcr Billing.ChargePermitFee
tf 03 cmd Billing.IssueInvoice
tf 04 evt Billing.InvoiceIssued
tf 05 evt Billing.InvoiceSent ->> 03
```

Namespaced lanes differ by Mermaid version (one per frame in 12, one per band and namespace in 13), so a `tf` frame without sources may link from a different frame than intended. A second event of the same command therefore lists the command explicitly, as frame 05 does.

## Connections read forward

The diagram reads left to right, so every arrow goes to a later frame, never back to an earlier one:

- Number frames in story order and keep elements that belong together next to each other: a screen and the command it issues, a command and the events it produces, an event and the read model that projects it. A read model's `->>` sources come **before** it, because a source declared later draws no arrow.
- When a later event must change what an earlier read model shows, do not draw an arrow back to it. Draw a new `rmo` frame of the same read model after the later event, sourced from the events that now matter, and give it its own consumer `ui` frame if a person looks at it. The earlier frame stays as it was: it showed that earlier point in the story correctly.
- When the natural place for a frame is taken, insert it just before or after rather than wiring across the gap.

## Common mistakes

- **`rf` with no source between the events of one command.** Consecutive `tf evt` frames in the plain Events lane already each get their arrow from the command; `rf` removes it.
- **One frame for an event several commands emit.** Draw the event after each command that emits it.
- **A section header written as a frame.** Section headers are `%%` comments.
- **`->> 1` for frame `01`.** No arrow is drawn and the render does not fail; repeat the exact digits.
- **Namespacing frames inside a module diagram.** Namespaced frames add lanes and change the inferred arrows; namespace only outside facts and overview frames.
- **Rules or outcomes in `gwt` or `note`.** Neither is drawn; use the Command rules table.
- **A cross-module flow updated in one place.** It belongs in the system overview, the source module's diagram and the target module's diagram.
