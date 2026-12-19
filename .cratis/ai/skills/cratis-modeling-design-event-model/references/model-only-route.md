<!-- cratis-ai-managed: skills/cratis-modeling-design-event-model/references/model-only-route.md -->
# Model-only route: Screenplay to Stage

## Contents

- Turn each outcome into a slice
- Complete example
- Validate, run, check, stop
- Common traps
- Know where execution stops
- Go deeper only when needed

Use this route when a complete written spec names the actors, rules and concrete examples. Treat it as agreed intent: start at the slices, record remaining gaps as assumptions, and use the written examples instead of another owner-confirmation round or lens sweep. If the intent is vague or disputed, use `cratis-modeling-discover-timeline`. This route ends at model verification, not a rendered application.

## Turn each outcome into a slice

1. Name the actor or trigger, the request and the visible outcome. A room coordinator registers a training room and sees it in the room list.
2. Put the decision in a command. Trace each input to the caller, existing state, generation or a rule. Name what gets refused and what guards it: value validation for a blank name, a uniqueness constraint for duplicate names, and a protected read for fallback eligibility that could change before append.
3. Record the accepted decision as past-tense facts. Give each fact one owning history: `FallbackSelected` belongs to the room receiving the fallback, not the room chosen as fallback.
4. Work backward from what the caller sees. Give the view a key, project facts into the read model, expose a query, and wire screen actions to the commands. Choose candidates from query results, but enforce eligibility in the command, not in the picker.
5. Specify an acceptance, a consequential refusal and the resulting view. Start from facts, issue the command, and check the facts, error or query result that the caller relies on.

## Complete example

Start a new application with `screenplay init <folder>` as described in `cratis-screenplay-onboard-workspace`. For this standalone example only, save the whole block as `rooms.play` in a folder containing only this model. Names are illustrative. Registration generates the room ID. Setting a fallback reads both the selected room and the candidate by ID. Retiring a room removes its view and releases the name.

```screenplay
domain Example.Training
command reads protected

concept RoomId   : Uuid
concept RoomName : String
  validate
    not empty message "Enter a room name"
concept AcceptsFallbackBookings : Bool

module Training
  form SetFallbackForm for SetFallback
    populate from item
    field fallbackId label "Fallback room"
      choose from query AllRooms show name
    columns manual
      column fallbackId

  feature Rooms
    slice StateChange RegisterRoom
      command RegisterRoom
        id              RoomId generated identifier
        name            RoomName
        acceptsFallback AcceptsFallbackBookings
        produces RoomRegistered
          for id
          name            = name
          acceptsFallback = acceptsFallback
        returns id
      event RoomRegistered
        name            RoomName
        acceptsFallback AcceptsFallbackBookings
      constraint OneRoomPerName
        unique name on RoomRegistered
        released by RoomRetired
        message "This room name is already registered"
      specification RegistersARoom
        when RegisterRoom
          for "11111111-1111-4111-8111-111111111111"
          name            = "Cedar"
          acceptsFallback = true
        then RoomRegistered
          for "11111111-1111-4111-8111-111111111111"
          name            = "Cedar"
          acceptsFallback = true
        then returns "11111111-1111-4111-8111-111111111111"

    slice StateChange SetFallback
      command SetFallback
        id         RoomId identifier
        fallbackId RoomId
        reads Room as source
        reads Room as fallback by fallbackId
        validate
          require fallbackId != id
            message "Choose a different room"
          require fallback.acceptsFallback == true
            message "The chosen room does not accept fallback bookings"
        produces FallbackSelected
          for id
          fallbackId = fallbackId
      event FallbackSelected
        fallbackId RoomId
      example ChooseBirch : SetFallback
        id         = "11111111-1111-4111-8111-111111111111"
        fallbackId = "22222222-2222-4222-8222-222222222222"
      specification SelectsAnEligibleRoom
        given RoomRegistered
          for "11111111-1111-4111-8111-111111111111"
          name            = "Cedar"
          acceptsFallback = true
        given RoomRegistered
          for "22222222-2222-4222-8222-222222222222"
          name            = "Birch"
          acceptsFallback = true
        when ChooseBirch
        then FallbackSelected
          for "11111111-1111-4111-8111-111111111111"
          fallbackId = "22222222-2222-4222-8222-222222222222"
      specification RefusesARoomThatDoesNotAcceptFallbacks
        given RoomRegistered
          for "11111111-1111-4111-8111-111111111111"
          name            = "Cedar"
          acceptsFallback = true
        given RoomRegistered
          for "22222222-2222-4222-8222-222222222222"
          name            = "Birch"
          acceptsFallback = false
        when ChooseBirch
        then error "The chosen room does not accept fallback bookings"

    slice StateChange RetireRoom
      command RetireRoom
        id RoomId identifier
        reads Room
        produces RoomRetired
          for id
      event RoomRetired

    slice StateView RoomList
      readmodel Room
        id              RoomId key
        name            RoomName
        acceptsFallback AcceptsFallbackBookings
        fallbackId      RoomId optional
      projection RoomProjection => Room
        from RoomRegistered
          id = $eventSourceId
        from FallbackSelected
        remove with RoomRetired
      query AllRooms => observable Room[]
      query RoomById => Room optional
        by id RoomId
      screen Rooms
        title "Training rooms"
        data Room[] via query AllRooms
        action RegisterRoom for screen
          label "Register room"
        action SetFallback for item
          label "Set fallback"
          with id from item.id
        action RetireRoom for item
          label "Retire room"
          with id from item.id
        table Room
          column name label "Room"
          column acceptsFallback label "Accepts fallback bookings"
      specification ShowsTheSelectedFallback
        given RoomRegistered
          for "11111111-1111-4111-8111-111111111111"
          name            = "Cedar"
          acceptsFallback = true
        given FallbackSelected
          for "11111111-1111-4111-8111-111111111111"
          fallbackId = "22222222-2222-4222-8222-222222222222"
        then query RoomById
          arguments
            id = "11111111-1111-4111-8111-111111111111"
          result
            id         = "11111111-1111-4111-8111-111111111111"
            fallbackId = "22222222-2222-4222-8222-222222222222"
```

## Validate, run, check, stop

From that folder, with `screenplay` and `cratis` available:

```bash
screenplay rooms.play --warnaserror
screenplay specs rooms.play
cratis screenplay validate rooms.play --executable --target cratis --name TrainingRooms -o plain --min-severity warning
```

`-o plain --min-severity warning` keeps a loop's output to the errors and warnings that matter. It changes only what is printed, not validation or the exit code.

Require zero compiler errors and warnings, all specifications passed with none unsupported, and passed target admission. Screen and form declarations are deferred by the backend specification runner; passing specs do not prove the UI. If any check fails, fix the reported model error or record the unsupported capability before trying to start Stage.

A sandbox run needs an explicit request; model acceptance is not permission to start one. With approval and local Docker running, keep the sandbox private and use synthetic inputs. Start with:

```bash
cratis run ./rooms.play --detach -o json
```

Wait for `ready`; retain the reported `stageApi` and `container`. If startup refuses the model, read the grouped issues. Do not change engines to bypass a refusal.

1. At the reported Stage API, use `/scalar/v1` or `GET /stage/routes` to find the declared routes and operation schemas (`GET /.cratis/commands` and `GET /.cratis/queries`). Send `RegisterRoom` once with `{"name":"Cedar","acceptsFallback":true}` and no ID; check that the command result succeeded and returned an ID.
2. Call `RoomById` with that ID. Check that the caller gets the same ID, name `Cedar` and `acceptsFallback` set to `true`. If the item is missing, check the reported Workbench for the fact and `/stage/read-models/{id}` for projected state rather than registering it again.
3. Record the model, engine, input and observed outcome. Run `cratis stop <container>` with the reported name and confirm removal. Report a sandbox result, not a built-application result.

## Common traps

- `PLAY0101`: put each input on its own indented line under `when RegisterRoom`; packing multiple inputs on the `when` line is not one value.
- `PLAY0351`: include the key (`id` here) in a `then readmodel` block, even when asserting just one other property.
- `PLAY0523`: an example must not assign a generated ID with `id = …`; supply the generated identifier with `for` under the example or the `when` step instead.
- `IdentityAllocation`: a specification that executes a generated identifier must supply a deterministic ID with `for`; the runner does not invent one.
- `PLAY0533`: a command needs a UI issuer, such as the screen actions above. A command declaration alone is not an entry point.
- `PLAY0008`: the Boolean primitive is spelled `Bool`, not `Boolean`.
- `PLAY0268`: `numbers exact` opts into authoring-only exact numeric literals; it cannot bind for execution.

## Know where execution stops

- A command can decide from a protected read only over a simple projection located by its event-source key. A join, reducer, child collection or payload-keyed view does not qualify. Keep each invariant with the history that owns it; use code for a decision that needs a different consistency boundary.
- Count with `increment target` or `decrement target` in a projection; `add target by 1` is a literal add that target admission refuses (`STAGE-ESM-017`).
- A reaction cannot read a view and produce a fact from it. Have it invoke a command that owns the decision and reads the state.
- What the sandbox runs, renders and refuses, with each diagnostic code, is listed in Stage's [ESM feature matrix](https://www.cratis.io/stage/reference/esm-feature-matrix); target admission reports the refusals that apply to your model.
- Do not model scoped or value-keeping constraints, closing streams or computed event tags as if Stage could enforce them. Those requirements need code-first delivery.

## Go deeper only when needed

The model compiles to Arc commands and queries, Chronicle events and projections, and Components screens. To turn it into an application, continue with `cratis-stage-render-slice` (profile `cratis/stage`), or `cratis-screenplay-handoff-slice` (profile `cratis/screenplay` or any `cratis/application/*`) for a hand-built target.

Where installed, use `cratis-screenplay-declare-slice` for additional constructs, streams and automation; `cratis-screenplay-model-interaction` for richer screens; `cratis-screenplay-specify-outcome` for more scenarios; and `cratis-stage-run-sandbox` for sandbox operations and capabilities.
