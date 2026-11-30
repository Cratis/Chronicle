<!-- cratis-ai-managed: skills/cratis-event-model-diagram/references/frame-patterns.md -->
# Event-modeling frames and patterns

## Grammar cheat sheet

**Frame prefix:** `tf` (timeframe — infers a relation to the preceding frame) and
`rf` (resetframe — suppresses that inferred relation; start an independent flow or an explicit side branch with it). `rf`
*replaces* `tf`; `tf N rf Name` is invalid.

**Frame:** `<prefix> <number> <type> <EntityName>`. Use a unique number for each frame. Numbers label references; their numeric order does not sort the timeline. Declare frames in story order.

| Type | Swimlane | Represents |
| --- | --- | --- |
| `ui` | UI / Automation | the interaction surface, usually the screen or wireframe named by the model |
| `pcr` | UI / Automation | a reactor or automation processor |
| `cmd` | Command / Read Model | a command |
| `rmo` | Command / Read Model | a read model |
| `evt` | Events | an event type, using the exact self-describing type name |

**Multiple sources (`->>`).** A read model or fan-in reactor fed by several
frames references them by frame number:

```text
rf 10 rmo AuthorActivity ->> 03 ->> 06 ->> 09
```

**Namespaces.** Mermaid groups a namespace and entity type into a swimlane; use `Module.Entity` to identify cross-module entities. Use it throughout the system overview.

**Comments.** `%% -- Section --`. A section header is a comment, never a frame.

## Behavior type to pattern

```text
%% -- State change: <CommandName> --------------------
rf 01 ui <ScreenName>
tf 02 cmd <CommandName>
tf 03 evt <EntityName><PastTenseVerb>

%% -- State view: CartItems (shown in CartScreen and CheckoutScreen) --
rf 04 rmo CartItems ->> 03
tf 05 ui CartScreen

%% -- Automation: <ReactorName> (reacts to our own event) --
rf 06 evt <EntityName><PastTenseVerb>
tf 07 pcr <ReactorName>
%% add the next two frames only when the automation invokes a command
tf 08 cmd <CommandName>
tf 09 evt <EntityName><PastTenseVerb>

%% -- Inbound translation: outside fact -> adapter -> local fact --
rf 10 evt <ExternalSource>.<FactName>
tf 11 pcr <AdapterName>
tf 12 evt <EntityName><PastTenseVerb>

%% -- Reshow the same read model in an independent interaction --
rf 13 ui CheckoutScreen ->> 04
```

- A state view's `rmo` references the event frames it projects from by number.
  Use `tf` for a first consumer immediately after the `rmo`; it auto-chains from
  the read model. For a later independent consumer, use `rf` and point `->>`
  at the `rmo` to avoid connecting to the immediately preceding frame. A passive
  read model has no consumer UI: use only the `rmo ... ->>` line with a `%% passive` comment.
- Translation crosses a vocabulary boundary. Inbound, draw the outside fact,
  adapter and local fact. Outbound, draw the private fact, a `pcr` frame for
  the publishing projection and the public contract (`evt`); publication does not prove delivery. A local
  reaction that requests follow-up work is automation, not outbound translation.

## Connections read forward

Write the causal flow left to right: the consuming frame cites its earlier sources with `->>`. This notation names a source frame, not a backwards business dependency. In practice:

- Number frames in story order and put elements that belong together next to each other: a
  screen and the command it issues, a command and the events it produces, an event and the
  read model that projects it. A read model's `->>` sources are frames that come **before** it.
- When a later event must change what an earlier read model shows, do not draw an arrow back to
  that read model. Draw a new `rmo` frame after the later event, sourced from the events that now
  matter (it is the same read model carried to a later state), and give it its own consumer
  `ui` frame if a person looks at it. The earlier frame stays as it was: it correctly showed
  that earlier point in the story. The model itself is unchanged; its projection simply
  consumes the later event.
- If the natural place for a frame is already taken, insert it just before or after rather than
  wiring across the gap.

## Common mistakes

- **A command that emits several events** chains them with consecutive
  `tf ... evt ...` frames. Do not fight the auto-chain with `rf`.
- **The same event emitted from several commands** gets its own `tf evt` frame at
  each emit point. Do not merge them into one.
- **A persona mistaken for a screen.** Give separate screens separate `ui` names; name the actor in the surrounding story.
- **A section header written as a frame.** Section headers are `%%` comments.
- **A cross-module flow updated in one place.** It needs three: the overview
  diagram, the source module's outputs, and the target module's inputs.
