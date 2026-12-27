<!-- cratis-ai-managed: skills/cratis-screenplay-recover-intent/references/running-system.md -->
# Collect evidence and test recovery

## Contents

- Bounded live walk
- Documentation-only intake
- Addressed history
- Replay and score
- Worked booking journey

## Bounded live walk

1. Agree the authorized environment, journeys, test identities and time or action budget. Name the isolated sandbox for any executable. Unattended means read-only. Get explicit approval for writes, a wider walk, running an executable or sending captures to a hosted model.
2. Record each step's input and visible outcome, including denials and empty states, with a step locator. Prefer synthetic values, and scrub captures before use. For example, opening Bookings and seeing room 12 on Monday is observed. The participant asking to open the edit form directly is a request, not an observed transition.
3. Keep the journey's exact scope in the ledger. For read-after checks, capture the state before and after approved actions. If you cannot observe either, record that gap rather than inferring that the action changed state.

Walk one state at a time: open, read, decide the next action.

- **Not a gate.** Ask once whether a running instance and a test account exist, then continue with source, documents and people. Without browser tools or access, name what is missing and which evidence it blocks; do not install tools to fill the gap. When access arrives, the walk confirms or corrects what was already derived.
- **Start at the entry.** Open the agreed start address first and describe that state before acting; it was reached by the initial load. Reach every later state by an action a participant can take from a state already described, so each one has a known way in. Do not open a later screen by its address to save steps.
- **What to do next.** Follow the agreed journey closely. With no journey named, visit each main section once, then the main action on the current screen, then a form with approved example values, then the screen that follows. Never submit a form just to see what happens.
- **What counts as a state.** A new address, or a major change on the same one: a dialog opens, a form is submitted, a refusal appears. Tell states apart by actor, journey and what is visible, because one address can show a refusal, a dialog and a completion. A tooltip, an opened menu or a spinner is not a state.
- **Sample, do not exhaust.** Open one page of a paged list, never every page, and sample a repeated layout once unless its differences answer a question. Skip sign-out, external links, destructive actions and administration unless they are in scope.
- **Describe each state three ways:** what it shows, how the participant got there ("clicked New booking"), and what can be done from it, phrased as intent ("the receptionist can book a room") rather than as a label.
- **Capture before and after.** Describe the state before an approved action and the state after it as two states, such as the empty Bookings list and the list holding the new booking. The difference between them is the observation; a single after-state cannot show what the action changed. Add the exact refusal text, the command, view or event you read into it marked as inference, and the follow-up that would establish the rule or the cause.
- **Stop** at the budget, at the journey's boundary, when no new state appears, or on unexpected production data, an access boundary or an unplanned change. Never guess credentials or reuse a token seen in an address. List the paths left unwalked; never call a walk exhaustive.
- **Group and account.** After the walk, group the states into journeys by actor and goal: one linear path is one journey, distinct sections are separate ones, and a journey usually holds three to twelve states. A state that fails to load or cannot be read does not end the walk: record it as failed and continue. Report per journey the states observed, skipped, blocked and failed against the budget.

## Documentation-only intake

1. Index the manuals, help pages, screenshots and other supplied material with short source IDs, URL or document name, and the section, page or figure that supports each claim. Quote sparingly and omit private data. Read the pages that describe the lifecycle first, then import and export field tables, which list stored fields that the walkthroughs leave out.
2. Mark claims about behavior **Stated**, even when phrased as a concrete walkthrough. Carry locators into screen descriptions and storyline notes. A screenshot may show labels and layout, not a transition, permission or storage effect.
3. Keep assumptions separate: mark proposed mechanisms **Inferred**, and preserve missing or conflicting behavior as **Unresolved** with the alternatives and an owner question. Manuals seldom state refusals or whether a record can be deleted: a `require`, a `unique` constraint or a removal without a source is an owner question, not a rule in the model, even when a check such as `PLAY0781` asks for one. The same goes for the legal `basis` of a purpose: leave it out, report the `PLAY0605` warning and ask the owner, because product documentation does not state why the operator may process the data. When a page names several targets or options, model them all or record the narrowing as an assumption. Values named as examples ("such as", "for instance") are not the full list, and a singular label does not prove a limit of one: ask for the list or the limit instead of closing it in an enum or a single reference. A doc walk can check the candidate against the text; without ground truth, report **plausibility**, not fidelity.
4. Declare a screen the text describes with its actions in the slice that owns its query, not as a free screen: an action on a free screen does not issue its command, so `PLAY0533` stays even with a form and an adopting slice. Keep free screens for screens whose data source the text leaves open. For a clean `--check all`, give every action that takes input or a selected item a command-bound `form` (`PLAY0532`), and give the shell a `layout` with a navigation outlet and a `contribute to` entry per top-level screen (`PLAY0537`).
5. Before you call the candidate complete, go back from the ledger to the model: for each documented operation, compare its inputs, choices, permissions, refusals and effects on related records with the slice that carries it. Model what is missing, or list it as omitted with its locator and the reason. The completeness checks and lineage find model elements without a source, never documented behavior that the model leaves out.
6. Without the MCP notes tools, list each Unresolved question with its anchor element and owner in the plausibility report, and add the notes once the tools are available.
7. Before a sandbox walk, run `cratis run <root> --verify -o json` (`cratis-stage-run-sandbox`). The Cratis CLI compiles with its own bundled Screenplay, shown by `cratis version`, which can refuse syntax the standalone CLI accepts or emit an ESM version its renderer does not admit (`CLI-RENDER-004`). Report a refusal as **not run** with its code. Do not strip a stated rule to get admitted: a stripped copy proves only the copy.

## Addressed history

Namespace observation compares event registrations, producer counts and subscriptions across the selected sequence, not an individual subject. An event of the expected type from another source in the interval can make that comparison look consistent.

1. Have the authorized operator establish the store, namespace, sequence, event-source ID and inclusive sequence bounds from the recording context or independent authorized evidence. For a fresh walk, capture the unfiltered tail of the same sequence before and after the action. Use the pre-action tail plus one (zero if the sequence was empty) through the post-action tail; if nothing was appended, the interval is empty. An empty sequence can return a sentinel, not a usable sequence number. Do not substitute a displayed label for an ID or a later tail for the recording's bounds.
2. Use the addressed `events get` query with the same store, namespace and sequence as the bounds. Its `--to` filter runs client-side; if access must stop at that bound, use an operator-approved bounded reader or leave the inference unresolved. Check the source, type and generation, sequence and relevant fact or correlation, not just that a row exists. Keep raw payloads with the operator; record the result and locator only.
3. Mark a matching, attributable event as corroboration of the specific inference. Absence outside verified coverage proves nothing. If the address, bounds, or attribution is missing or ambiguous, leave the inference unresolved even when `conform-namespace` reports no drift.

## Replay and score

1. Compile the candidate and run only with permission in the named, disposable Stage sandbox. Check `GET /stage/status` for `ready`; inspect `/stage/semantic/admission` when refused and check for unsupported artifacts even when ready. A passing specification or usable list does not prove the actions can run.
2. Verify each replayed entry point is reachable and each input has a real action and form that can send the required values. Stage builds fallback screens from commands and read models only when the model declares no screens. An authored list does not get a fallback command form. An API call or a screenshot is not a substitute for a missing UI step.
3. Use **Acting as** to select the equivalent modeled user when the journey requires one. Stage builds one authenticated witness from roles and literal-string claim requirements in the user's persona policies; it uses a deterministic satisfiable branch, not every alternative. It skips and logs policies it cannot synthesize, including anonymous requirements, negation, role requirements expressed as claims and nonliteral claim comparisons. Verify the actual roles and claims before scoring; **No acting user** is anonymous. Use loopback-only Docker port bindings when remote user selection is enabled for container networking.
4. Reset to equivalent fixture state and replay the same steps and inputs in order. At each step compare visible state, success or exact rejection text, and the read after the action: compare relevant rows or values and confirm a rejected action left them unchanged when that is part of the evidence. Run a negative control for every pass-critical assertion: for example run it on pre-action state or substitute a deliberately wrong expected value and require the assertion to fail.
5. Record **pass** only when every kept step and its controls match. Record owner-decided changes explicitly and verify against the new expectation; do not count them as matches to the old behavior. Record **fail** with the first unexplained difference and the step/evidence row, **not run** with the blocker (including unavailable input or caller), or **undecided** with the unreadable, nondeterministic or otherwise ambiguous evidence. A control that does not fail leaves its check open, never passed.
6. Feed differences back to the ledger and owner, not silently into the model. If the team owns the original and approves the reads, probe a few additional read cases on both systems and compare status, fields, order and values; normalize IDs and clocks only where known to be generated. Cases without verified ground truth remain outside fidelity coverage.

## Worked booking journey

This candidate explains the recorded input and list. The generated booking identity is an inference, not a claim about the original. Add a scrubbed `image` only if one is available; keep the duplicate-booking question open.

```screenplay
concept BookingId : Uuid

persona Receptionist
  description "Signed in at the desk in frames 1–12"
  goal "Book a room for a walk-in guest"

user desk "Desk clerk" as Receptionist

shape BookingRow
  room String
  day  Date

screen Bookings
  title "Bookings"
  description "Observed in frames 10–12"
  data BookingRow[]
  table BookingRow
    column room
    column day
  section bookingInput
    title "New booking"
    on click
      navigate to BookingEntry

module FrontDesk
  form BookingForm for BookRoom
    field room
    field day

  feature Reservations
    slice StateChange ReserveRoom
      description "Inferred: no frame shows storage"
      command BookRoom
        bookingId BookingId generated identifier
        room      String
        day       Date
        produces RoomBooked
          for bookingId
          room = room
          day  = day
      event RoomBooked
        room String
        day  Date
      screen BookingEntry
        title "Book a room"
        description "Observed in frames 1–9"
        action BookRoom
          navigate to Bookings

    slice StateView ListBookings
      readmodel Booking
        bookingId BookingId key
        room      String
        day       Date
      projection BuildBookings => Booking
        from RoomBooked
          bookingId = $eventSourceId
          room      = room
          day       = day
      query AllBookings => Booking[]
      uses screen Bookings
        data BookingRow via query AllBookings

storyline WalkInBooking "Book a room for a walk-in"
  screen BookingEntry "Receptionist enters room and day (frames 1–9)"
  command BookRoom "Inferred from the submit in frame 9"
  screen Bookings "The new booking is listed (frame 12)"
```

Open the booking entry screen (use **New booking** for setup if the recording starts at the form), submit a room and day absent from the fixture and check that the list opens with the new row. Check for the same row before the action as a negative control. If the only evidence were a matching row in the final frame, the claim that the action created it would remain undecided.
