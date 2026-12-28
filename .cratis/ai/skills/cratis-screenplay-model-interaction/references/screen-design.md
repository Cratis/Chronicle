<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/screen-design.md -->
# Screen design

## Contents

- Plan the flow before any screen
- Interaction steps around a command
- One result per step
- One actor per screen
- Name the source of every value
- Screen patterns
- Worked example
- Change a screen in place
- What screen design is not

Decide what each screen is for before deciding how it is laid out. This file is the planning walk; the `SKILL.md` capability catalog is the syntax. The steps below are a way to think about a flow, not declarations: one `screen` can appear in several steps.

## Plan the flow before any screen

Plan every screen of a flow before declaring any of them.

1. List the screens in the order a person meets them. For an existing model, read the `screen` declarations; do not list them from memory.
2. Write one entry per screen in the shape below. Two or three sentences per screen is enough.
3. Follow every navigation. The target screen must exist and its entry must say how the person arrived.
4. Mark a gap; do not fill it. Gaps are a value with no source, a screen with neither data nor an action, an action nobody can reach, and a state nobody designed.
5. Ask the person who owns the flow to confirm or correct the entries. Declare screens only after that, and layout after the screens.

```text
<Screen>
  Actor:      <the one persona whose turn it is>
  Shows:      <the view and the fields that matter, in plain words>
  Arrived by: <entry point, action or navigation, and the identifier passed>
  Can do:     <each intent: one command or one navigation>
  States:     <empty, refused, not allowed: what the person sees and can do next>
  Gaps:       <none, or what has no source or no target>
```

Add only the screens, dialogs and confirmations the request names. When another one would help, list it with what it would show and let the person choose.

## Interaction steps around a command

For a `StateChange` slice, sort what happens on the screen by the command:

| Step | What it holds | Typical declarations |
| --- | --- | --- |
| Pre | What the person does to supply the command's inputs: select a row, filter the list, open the dialog that holds the form, fill in the form. | `on select`, a filter, `open dialog`, `form` fields, `populate` |
| Slice | The submission, once. | `action <Command>`, or the form's submit |
| Post | Only what follows the command: go somewhere, confirm, re-read. | `on submit`, `on success`, `navigate to`, `notify`, `refresh`, `close dialog` |

- Test each step with "does the command need this to have happened first?". If yes, it is a pre step. A dialog or wizard page that holds the form is a pre step.
- Read the steps as a story: prepare, submit, what follows. If preparation comes after the submission and the same command runs again, the order is wrong.
- A step is one action by the person and one result. Add a step only for an action the request names.
- Steps are presentation only. Validation, a guard on what the command accepts and a computed value belong to the slice and its specifications (`cratis-screenplay-declare-slice`, `cratis-screenplay-specify-outcome`).

For a `StateView` slice there is no submission. Pre is what happens on entry (an availability gate, a preset filter). Post is what the person does with the data: select a row, narrow the list, open the details. If the person can also change something there, that is another slice; model only the action or navigation that reaches it.

## One result per step

- A step that shows state shows one screen and one view: the view that answers the question the person has at that point. Which views a screen with several areas needs is decided in `cratis-modeling-design-event-model`.
- A submission step shows no view. What the person sees next is its own post step.
- Navigation to a screen that shows one record passes that record's identifier: `navigate to <Screen> by <param>` from a row, or `with <name> from <binding>` after a submit. Pass a value the slice already has; do not invent a field to carry it.
- The name after `by` is the target screen's key: the name in its `data … by <key>`. It is not the row's field. The two differ when the detail has its own read model with another key name. With a row field `id` and a detail screen that reads `data MemberDetail via query MemberById by memberId`, write `on row-click navigate to MemberDetails by memberId`. Writing `by id` compiles without a diagnostic, and the detail screen opens without its key.
- Choose what a row offers by what the person wants to do with it:
  - act on it: `action <Command> for item`
  - see it beside the list: `show <Screen> by <key> from <table>.selection` in a template slot
  - open its page: `on row-click navigate to <Screen> by <key>`
- Check what the name after `by` refers to in each place:

  | Where | The name after `by` is |
  |---|---|
  | `navigate to <Screen> by <key>` | The target screen's key. The row's field can have another name. |
  | `show <Screen> by <key> from <table>.selection` | The shown screen's key, and also a field on the selected row. When the row has no such field, add it to the row type or key the shown screen by a field the row has. |
  | `data <ReadModel> via query <Query> by <name>` and `populate via query <Query> by <name>` | A `by` or `filter` parameter of the query, or the read model's `key` property. |

  The compiler warns when it can tell that a name is wrong: `PLAY1265` for navigation, `PLAY1266` for a table selection and `PLAY1267` for a `data` or `populate` lookup. It stays silent when it cannot resolve the row type, query or key, so a clean compile does not prove the name; an older compiler never warns.

- Order the steps so that no state appears before the step that leads to it.

## One actor per screen

- Before adding a screen ask "whose turn is it in the story?". While the answer is the same persona, stay with that persona's screens.
- Move to another persona's screen only at a real hand-off, where the work cannot continue until someone else acts.
- Do not add a screen per persona for symmetry. A change that another persona could see earns a screen only when that person would look at it as the next step of the story.
- A persona the story names who has no screen in the flow is a gap to raise. Either a screen is missing or the persona does not act in this flow.

## Name the source of every value

Every value a screen shows or captures has exactly one named source:

| Source | Use it for | Rule |
| --- | --- | --- |
| A view field | Anything displayed | Name the read model and the field. The screen reads it through a query. |
| An input | What the person types or picks | It is an input of the command. A picker's choices are displayed values, so they come from a view. |
| Trusted context | The caller, the tenant, the time, a generated identifier | The server supplies it. The form never asks for it. See [Decision inputs](decision-inputs.md). |

- A displayed value never takes the command it submits as its source.
- A value with no source is a model gap. Record it in the screen's `Gaps` line and take it back to the model; do not invent a field or a default on the screen.
- List only what the screen shows or captures. Do not add fields in case they are needed later.
- For a compiled model, check the trace with the lineage command in `cratis-screenplay-accept-model`.

## Screen patterns

Decide which pattern a screen is before writing its `data` and `action` lines. The pattern tells which view and which command the screen needs.

### Input screen

The person fills in a form and submits, and a fact is recorded.

- The form fields are the command's inputs.
- A blank creation form needs no view. An input screen that shows current state before the person acts (what is still available, what is still owed) also needs `data <ReadModel> via query <Query>`.
- Name where the person lands after success: the screen for the new record, or the list that now contains it.

### Status screen

The person looks at where something stands and decides what to do next.

- `data <ReadModel> via query <Query> by <param>` supplies the current state. A status screen with no view is a gap.
- An action that is always offered is a plain `action`. An action that depends on the record's state is a guarded action. Never describe the difference only in prose.

### List with an empty state

- A list screen is `data <ReadModel>[] via query <Query>`. Make the query `observable` when the screen's own commands change the list.
- An empty list is a state of the same screen, not another screen. Write in the plan what the person sees and can do when there are no rows.
- Offer the creating command as `action <Command> for screen`. It needs no selected row, so an empty list is never a dead end.
- How the empty state is drawn belongs to the renderer or the hand-written page (`cratis-arc-react-bind-slice`, profile `cratis/arc/react`).

### Error state

The person acts and the command is refused: no fact is recorded, and the person is told why.

- The reason the person is given is the `message` of the rule or constraint that refuses the command. Write it in the domain's language, so the person knows what to do next.
- A refusal is not a screen. One screen covers its refusals. Pin each refusal with a specification (`cratis-screenplay-specify-outcome`).
- Name the way out: correct the input and submit again, or take another action on the same screen. If neither is possible the flow has a dead end; record it as an open question.
- Where an interaction runs the command itself with `execute`, put what happens after a refusal under `on failure`.

## Worked example

One flow for one actor, the harbour clerk. The list is the status screen, and `BookBerth` is offered `for screen`, so it works on an empty list. The form is the pre step, its submit is the slice step, and `on submit` is the post step, passing the new booking's identifier to the single-record screen. The constraint's message is the error state.

```play
domain Example.Marina

concept BookingId : Uuid
concept BerthName : String
  validate
    not empty message "A berth needs a name"
concept BoatName : String

module Marina
  form BookBerthForm for BookBerth
    field berth label "Berth"
    field boat label "Boat"
    on submit
      navigate to BookingDetails
        with id from id

  feature Bookings
    slice StateChange BookBerth
      command BookBerth
        id    BookingId generated identifier
        berth BerthName
        boat  BoatName
        produces BerthBooked
          for id
          berth = berth
          boat  = boat
        returns id

      event BerthBooked
        berth BerthName
        boat  BoatName

      constraint OneBookingPerBerth
        unique berth on BerthBooked
        message "This berth is already booked"

    slice StateView OpenBookings
      readmodel Booking
        id    BookingId key
        berth BerthName
        boat  BoatName

      projection BookingProjection => Booking
        from BerthBooked
          id = $eventSourceId

      query OpenBookings => observable Booking[]
      query BookingById => Booking optional
        by id BookingId

      screen Bookings
        title "Open bookings"
        data Booking[] via query OpenBookings
        action BookBerth for screen
          label "Book a berth"
        table Booking
          column berth label "Berth"
          column boat label "Boat"
          on row-click navigate to BookingDetails by id

      screen BookingDetails
        title "Booking"
        data Booking via query BookingById by id
        summary Booking
          field berth label "Berth"
          field boat label "Boat"
```

| Where | Value | Source |
| --- | --- | --- |
| `BookBerthForm` | `berth`, `boat` | inputs of `BookBerth` |
| `BookBerth` | `id` | generated by the server and returned |
| `Bookings`, `BookingDetails` | `berth`, `boat` | `Booking`, projected from `BerthBooked` |

The example declares no entry point, so `--check navigation` reports its screens; see [Navigation reachability](navigation-reachability.md).

## Change a screen in place

1. Read the existing screen, its form and the entries of the flow it belongs to before changing anything.
2. Change only what was asked. Keep every other line, including its order.
3. A new step in the story is a new slice or screen, not a rewrite of an existing one.
4. After the change, redo the source table for the values you touched and follow the navigations that lead to and from the screen.

## What screen design is not

- Not a position on a timeline. A screen is a declaration in a slice. It hosts every action the person can reasonably take there, and an action can be offered on several screens.
- Not a mockup. A drawn page is never evidence for the model. A sketch or mockup can travel with the screen as authoring metadata, and it changes nothing the compiler checks.
- Not a business rule. A guard on a screen decides what is offered; the command decides what is accepted.
