<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/references/reading-lenses.md -->
# Read a whole application through five lenses

Use this when the whole application is in scope or nobody can yet name the journey to trace. The lenses find the journeys and their candidate slices; each chosen journey is then traced with the default path. Everything a lens finds is a hypothesis to put to the requester or their named decision owner, labelled as the skill's labels require, never a settled slice. The names below (a clinic, `BookVisit`, `VisitBooked`) are illustrative.

## The five lenses

Read every pass through the same five lenses, only as deep as the pass needs. Start with entry points and persistence writes: they carry the most signal. Tests, user interface and documents then name, order and corroborate what those two found.

| Lens | What to read | What it gives |
| --- | --- | --- |
| **Entry points** (look hardest) | Routes, controllers, handlers, message listeners, scheduled jobs, outbound clients | Each entry point is a candidate slice. The request and response shapes hint at fields; the caller hints at who or what triggers it. |
| **Persistence writes** (look hardest) | Inserts, updates, deletes, saves, status changes, migrations | Each write is a candidate fact. The stored values are its candidate content; a status or enumeration column shows a lifecycle; a derived or joined query shows a candidate view. |
| **Tests** | Test names, fixtures, error cases | Vocabulary only: the business words, which refusals someone cared about, and realistic example values. |
| **User interface** | Templates, views, components, forms, navigation | Forms and buttons are where a person decides, list and detail pages are views, page order proposes the journey order, and visible labels are the business words. |
| **Documents** | Overviews, decision records, interface descriptions, diagrams, user stories, acceptance text, deployment and schedule configuration | Vocabulary, stated purpose, the order of steps, the systems around this one and the reason behind a decision. Configuration shows integrations and jobs the code alone hides. |

Rules that keep each lens honest:

- **Tests show vocabulary, not shape.** A test's arrange, act and assert do not decide what a slice's given, when and then hold, and a mock, repository or setup call is never history. Write examples with `cratis-screenplay-specify-outcome`.
- **This lens reads the user interface's source.** Walking a running instance is `cratis-screenplay-recover-intent` (profile `cratis/screenplay`). Its click path proposes an order; confirm that order against entry points and persistence writes.
- **Trust documents least on what the system does today.** They state intent and go stale. A documented step still has to be found in the code; until it is, record it as **unknown** (documented only) with the document's section and date as locator.
- **In doubt, ask which documents describe the business.** List the candidates in one question, then continue with the code and the unambiguous documents. A committed document is not authoritative because it is committed.
- **A generic engine is not the model.** When the code is a configurable engine (templates, schemas, configurable entities), trace one real case it handles.
- **A disagreement between lenses is a question, not a slice.** A route nothing calls, a table nothing writes, a test for removed behavior, a screen without a backend, a document describing a flow the code lacks: record each as **unknown** with both locators and the owner who can settle it.

## From code to candidate slices

| In the code | Candidate |
| --- | --- |
| A write to storage | A **proposed fact**, past tense, in business words (`VisitBooked`, not "visit row inserted"). Several writes in one call are one decision with possibly several facts: ask. |
| An inbound call a person triggers from a form, button or page | A state change slice (a screen and its command) when it writes; a state view slice (a screen and the view it reads) when it only reads. The controller is evidence; the person's decision is the command. |
| An inbound call nobody types: a scheduled job, a listener for a fact of this system | An automation slice. |
| An inbound call from another system: a webhook, a message, a polled record | An inbound translation slice; behavior that follows it is its own automation slice. |
| An outbound call to another system: an HTTP client, mail, payment, a published message | An automation slice that reacts to a fact, makes the call and records the outcome as a fact. |
| A read endpoint, query or join | A view, fed by the facts behind the tables it reads. |
| A row that is only read and never written by this system | Reference data from outside: ask where it comes from; do not invent a fact for it. |

Class, table and route names are locators, never slice or fact names. Slice kinds and their rules belong to `cratis-modeling-design-event-model`; this table only says which kind a signal suggests.

## Progressive passes

Do not detail everything at once. Each pass ends with a report and a question, and the person chooses where to go next.

1. **First pass: every area, high level.** Read broadly through the five lenses and group what you find into areas. An area is a journey from trigger to outcome, never one route, controller or create, read, update or delete operation: registering, finding, viewing and updating an owner are one area although the code splits them. Name each area and its business milestones only: no fields, examples or rules. Report the areas and ask which one to detail. Never pick for the person.
2. **Each later pass: one area, the one the person chose.** Trace its whole journey from trigger to outcome with the default path, not only its first slice. Stay inside the depth the pass has:

   | Pass depth | Slices | Fields | Outcomes |
   | --- | --- | --- | --- |
   | High level | One area per journey, milestones only | None | None |
   | Flow | The real sequence of commands, facts and views in one journey | Identifying and business-critical only | One success and the one or two refusals that matter |
   | Deeper | Sub-journeys, alternate paths, automations | The full business field set | Refusals and edge rules, each traced to the point that enforces it |

   Deeper means more business (decisions, rules, ways to fail), never more technical detail.
3. **End every pass the same way.** Report what the pass added, what is still open, and the sub-journeys found inside the area. Then ask: which area next, deeper here, or stop. Stop when the person says stop; areas not chosen stay at high level.

Ask only what the code cannot tell you: usually the order of steps and unclear business requirements. Propose first ("the owner picks a pet and then books a visit: is that the real sequence?"). Never place a step at a guessed position; where neither code, a walk nor a person settles the order, leave it **unknown**.

## The person outranks the code

When the requester or their decision owner contradicts the code, the candidate follows the person, and what the code does stays in the trace as a decision row with its label and locator. For example: the code lets a booked visit be cancelled and the owner says that never happens, so the candidate has no cancellation, and the row records the cancel path as inferred from inspection and deliberately left out. This shapes the candidate only; it does not accept the model, and in a baseline comparison it does not decide which side changes.

## Decision records

Record every decision made while turning code into candidates, in the same pass as the candidate it explains, not in a write-up at the end. An answer from the person is a decision too. Use table rows, not prose:

| Decision | Why | Locator | Settled by |
| --- | --- | --- | --- |
| The visit form's handler and the visit insert become `BookVisit` and `VisitBooked` | One decision, one write | Handler symbol; table | code |
| `PetType` is called Species | The owner's word | Entity symbol | person |
| Cancelling a visit is left out | The code allows it; the owner says it never happens | Cancel route | person |
| The audit table is not a candidate | Technical; no business decision | Table | code |
| A failed booking is refused | No test covers the failure path | Handler symbol | assumed |

Record at least these kinds: a code construct mapped to a candidate, an order, a conflict between code and document, a code term mapped to a business term, the person overriding the code, a merge or split, something deliberately left out, reference data, and an assumption.

**Settled by** is one of `code` (derived from what was read), `document` (stated only; name the document), `person` (they said so) or `assumed` (neither; still open). An `assumed` row is also an **unknown** finding with the question that would settle it. Give every row a locator precise enough to find again: a symbol, route, table, test or document section, never "the visit code".
