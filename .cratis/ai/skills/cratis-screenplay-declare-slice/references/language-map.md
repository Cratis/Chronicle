<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/language-map.md -->
# Screenplay language map

## Contents

- Structure and values
- State change and state view
- Automation
- Translation
- Specifications
- Screens and UI composition
- Access, audience and compliance
- People, story and notes
- Sign-in and onboarding
- Extensions and agents

Every construct of the language in one line, with the skill that teaches it. Skills are named, not linked, because not every installation carries all of them.

## Structure and values

Taught in `cratis-screenplay-declare-slice`.

| Construct | States |
| --- | --- |
| `domain`, `numbers exact`, `command reads protected`, `reaction batches atomic`, `time zone` | Application-root preambles. |
| `module`, `feature`, `slice <StateChange\|StateView\|Automation\|Translate>` | Containers; the address of everything inside. |
| `import`, `depends on`, `shows event\|readmodel` | Composition, dependency and board placement. |
| `concept`, `type`, `generate`, concept `validate` | Named values, shapes and system-created values. |
| `description`, `documentation`, `file`, fenced body, `implementation`, `hint` | Text, navigation and code bodies. |
| `context`, `identity`, `provide`, `$context`, `$identity`, `$env` | Call context. |
| `seed`, `example` | Initial events and named sample values. |

There is no store or event-model construct: one application is one event store and one event model. A separate document store is a named `sink`; a separate event store or event model is a separate application reached through public events declared `from "<store>"`. A command that appends to two event stores cannot be expressed. `GEN0062` and `GEN0063` report unsupported backend-scope provenance and same-name collisions across scopes, not the two-store command itself. Details in `references/reducers-graphs-sinks.md` under "Stores and event models".

## State change and state view

Taught in `cratis-screenplay-declare-slice`; streams and evolution in `cratis-screenplay-streams-and-consistency` (profile `cratis/screenplay`).

| Construct | States |
| --- | --- |
| `command` | A decision: input, `reads`, `validate`, `authorize`, `produces`, `returns`, `concurrency`, `calendar`, `handler`. |
| `event`, `public event`, `generation`, `tag`, `subject` | A recorded fact and its metadata. |
| `constraint` | Uniqueness the event store enforces. |
| `eventsource`, `stream`, `streamId`, command `stream` | Named event source types and streams. |
| `readmodel`, `key`, `passive`, `sink` | A derived view and where it is stored. A sink places read models and graphs, never events. |
| `projection` | Events to read model, declaratively. |
| `reducer` | Events to read model, in code. |
| `graph`, graph projection, graph query | Node-and-edge views. |
| `query` | A question: `observable`, `by`, `filter`, `scoped to`, `narrow`, `performer`. |

## Automation

Taught in `cratis-screenplay-model-automation` (profile `cratis/screenplay`).

| Construct | States |
| --- | --- |
| `reaction` | System-initiated work: `when <Event>`, `when <Trigger>`, `every`, `at`; `runs as system`, `from`, `where`, `reads`, `invokes`, `produces`, `on refused`. |
| `trigger` | A host signal with typed values. |
| `operation` | External work a command performs, with `execute` and `compensate`. |
| `system`, `ability`, `setting`, `activation`, `secret` | An external system and what it can do. |
| `statemachine` | States of a read model and the transitions between them. |
| `workflow` | A long-running process: `trigger`, `action`, `decide`, `wait`, `approval`, `foreach`, `join`. |

## Translation

Taught in `cratis-screenplay-model-translation` (profile `cratis/screenplay`).

| Construct | States |
| --- | --- |
| `slice Translate` with `direction inbound\|outbound` | A crossing between vocabularies. |
| `capture` | External data to events: `source`, `key`, `map`, `translate`, `split`, `append … when`, `children`, `nested`. |
| `public event`, `event … from "<origin>"`, `import Qualified.Name` | Contracts shared between applications. |

## Specifications

Taught in `cratis-screenplay-specify-outcome`.

| Construct | States |
| --- | --- |
| `specification` with `given`, `when`, `then` | An executable example of an outcome. |
| `parameter`, `case`, `generated` | Parameterized cases and pinned generated values. |
| Lifecycle specifications | Expected state-machine and workflow progress. |

## Screens and UI composition

Taught in `cratis-screenplay-model-interaction`.

| Construct | States |
| --- | --- |
| `screen`, `data … via query`, `action`, `section`, `table`, `summary` | What a person sees and can do. |
| `form`, `field`, `shape` | Command input. |
| `toolbar`, `item`, `button` | Grouped actions; `choose … from query` gives one invoker a picker. |
| `on <trigger>` interactions, `behavior`, `uses` | What happens on an event in the UI. |
| `layout`, `screen template`, `dialog template`, `arrangement` | Reusable page structure. |
| `outlet`, `contribute to`, `navigation` | Extension points and menus. |
| `design system`, `theme`, `ui profile`, `sample data` | Look and feel and design-time data. |
| `exposure`, `instance` | Configurable component surface. |
| `$strings.<path>` | Localized text. |

## Access, audience and compliance

| Construct | States | Skill |
| --- | --- | --- |
| `policy`, `authorize` | Who may call. | `cratis-screenplay-declare-slice` |
| `audience`, `availability`, `available for\|when\|with` | Whether a capability is offered. | `cratis-screenplay-availability` (profile `cratis/screenplay`) |
| `rehearsal`, `grants`, `suspends`, `setting … in <Rehearsal>` | A stage inside production with its own preset, settings and access. | `cratis-screenplay-availability` (profile `cratis/screenplay`) |
| `purpose`, `pii`, `secret` markers | Why personal data is processed and which values are protected. | `cratis-screenplay-declare-slice` |

## People, story and notes

| Construct | States | Skill |
| --- | --- | --- |
| `persona` | A kind of person, with goals and a policy. | `cratis-screenplay-declare-slice` |
| `user` | A named example person acting as personas. | `cratis-screenplay-edit-workspace` |
| `storyline` | An ordered walk through declarations. | `cratis-screenplay-edit-workspace` |
| `sticky note` | A board annotation. | `cratis-screenplay-edit-workspace` |

## Sign-in and onboarding

Taught in `cratis-screenplay-authentication-and-onboarding` (profile `cratis/screenplay`).

| Construct | States |
| --- | --- |
| `authentication` with `provider` | How people sign in. |
| `signup`, `invite`, `legal terms`, `offering`, `emails` | How tenants and members join. |

## Extensions and agents

| Construct | States | Skill |
| --- | --- | --- |
| `extension` contract file | What a packaged extension offers: settings, abilities, triggers, components. | `cratis-screenplay-author-extension` (profile `cratis/screenplay`) |
| `system … extension "<id>"` | Using an extension. | `cratis-screenplay-author-extension` (profile `cratis/screenplay`) |
| `agents` | Which commands and queries automated agents may call. | `cratis-screenplay-accept-model` |
