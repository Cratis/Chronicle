<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/queries.md -->
# Read models and queries

## Contents

- Read models
- Read-model keys
- Passive read models
- Queries
- Result shape and `observable`
- Parameters: `by` and `filter`
- Queries that feed a picker
- Text search filters
- Filter by a value in a child collection
- Scope
- Reads relative to the caller
- Authorization and availability
- Performer
- Row status tones
- Fixed clock filters
- Days between two dates (preview)
- Query calendars

Names in the examples are illustrative.

## Read models

A `readmodel` is the shape a consumer reads, declared in a `StateView` slice. Design it from the question a screen, a command or an automation asks, not from the events. One read model per question; do not share one wide shape between unrelated consumers.

```play excerpt
readmodel DeskRow
  deskId   DeskId key
  floor    Int
  bookedBy String optional
  tags     String[]
```

| Member | Purpose |
| --- | --- |
| property lines | Scalars, concepts, application-root `type` shapes, collections (`[]`) and `optional` values. |
| `key` after a property | Marks an identifying property. |
| `passive` | The view is computed on demand for command decisions and is not stored. |
| `sink <Name>` | Stores the view in a named sink instead of the default. |
| `description`, `documentation`, `file` | Text and navigation. |

Identify the source of each result: usually a projection, sometimes a reducer or a graph query’s `return` mapping. A capture appends events rather than populating the view directly.

## Read-model keys

- Mark the identifying property `key`. A key part is required and is never a collection.
- Several `key` properties form a composite identity; each part is scalar. A single `key` property may instead have a composite `type`.
- Keys describe how an instance is looked up by queries and command `reads`. They do not route events: the projection selects the instance on each `from` (see Routing: which instance an event changes, in [projections.md](projections.md)).
- Without any `key`, the identity is inferred from one unambiguous keyed query or a single property ending in `Id`. State it explicitly.

## Passive read models

Write a bare `passive` line when a view exists only so commands can decide. It is replayed from events when a command reads it and is never materialized, so it has no sink and no query. A passive read model that no command reads warns (`PLAY0860`). The default is a stored view; passivity is never inferred.

## Queries

```play excerpt
query AllDesks => observable DeskRow[]
  authorize Staff

query DeskById => DeskRow optional
  by deskId DeskId

query DesksByCause => DeskRow[]
  filter cause String
```

| Member | Purpose |
| --- | --- |
| `=> [observable] <Type>[[]] [optional]` | The result. |
| `by <name> <Type>` | The identifying lookup parameter. |
| `by` block of `<name> <Type>` lines | Composite lookup: every key part of the read model. |
| `filter <name> <Type> [optional]` | Narrows a list by equality with a same-named property of the same scalar type. |
| `filter <name> String optional matching <condition>` | Searches one or more text properties with one argument; see Text search filters. |
| `scoped to <scope>` | Whose rows the query returns. |
| `authorize <policy expression>` | Who may call it. |
| `narrow <Policy>` | Drops each row of a list the policy denies for the caller. |
| `available …` | Whether it is offered; see the `cratis-screenplay-availability` (profile `cratis/screenplay`) skill. |
| `performer` | Code that computes the result. |
| `graph <Graph>` after the result, with `match` / `where` / `return` | Reads a graph; see Graph queries in [reducers-graphs-sinks.md](reducers-graphs-sinks.md). |
| `description` | Meaning. |

An unfiltered collection query needs only the result type when the read model already is the answer.

## Result shape and `observable`

| Result | Meaning |
| --- | --- |
| `=> Row[]` | A list, answered once. |
| `=> Row optional` with `by` | One matching instance or none. Use for lookup by key. |
| `=> observable Row[]` | A list that stays current: the caller receives a new result whenever the read model changes. |

Required singles (`=> Row`), optional singles without `by`, and filters on singles are refused by the declarative read-model binder (`PLAY0268`). Choose `observable` for open worklists and other views that must stay current after a command, and a snapshot for one-off lookups or reports. The reference runner answers with a snapshot regardless of delivery; check the live shape against the target.

## Parameters: `by` and `filter`

- `by` identifies by a named read-model property. `filter` narrows a collection by equality; the argument must name a read-model property of the same primitive, concept or enum scalar type, ignoring optionality. An absent optional filter does not narrow. Filter names must be distinct and must not repeat a `by` argument.
- A composite lookup is a bare `by` line followed by at least two `<name> <Type>` lines naming the read model's key parts. Pair it with an `optional` single result.
- Take the key from the signed-in caller with `by <part> <Type> from $identity.id` or `from $identity.userName` (ESM v83); see Reads relative to the caller below.
- Supply other executable parameters from the caller. A `from <source>` suffix other than the caller sources below, and a composite `by` on a collection (outside caller-sourced parts), are refused at binding (`PLAY0268`).
- Concept `validate` rules apply to parameters: a malformed value is a validation rejection, not an empty result.

## Queries that feed a picker

A form-field or toolbar `choose` needs a list query whose rows carry the shown field. A toolbar picker also needs exactly one row key of the input's concept and no parameter the caller must supply (`PLAY0913`). An absent optional filter does not narrow the list.

The compiler infers a form picker only when exactly one list query returns a read model keyed by the input's concept. If two list queries return it, write the `choose` line. For input precedence and where to write the line, use `cratis-screenplay-model-interaction`, Command inputs and pickers.

## Text search filters

For a search box, declare one optional `String` filter with `matching`. A bare `filter title contains search` is not valid (`PLAY0049`), and neither `where`, an `argument` binding nor a case modifier is part of this syntax.

```play excerpt
query SearchBooks => Book[]
  filter search String optional matching title contains search or author starts with search
```

- `title` and `author` are scalar `String` or String-concept properties of the result's read model. Each comparison puts a row property on the left, this filter's name on the right and uses `contains` or `starts with`; join comparisons with `and`, `or` or parentheses.
- Comparisons inside `matching` are case-insensitive. Equality filters and policy `contains` stay ordinal and case-sensitive.
- An omitted optional argument or `""` does not narrow the result; a supplied `null` is refused. The server does not trim.
- It needs a declarative read-model collection query, not a single result, a `from` source, a graph or a performer (`PLAY0268`). It combines with `by` and other filters using AND.
- Wire a table's search box with `search sets` (see `cratis-screenplay-model-interaction`). In a specification, `when query SearchBooks` takes `search = "..."` like any filter argument.

Language: query search filters. Table wiring: table search (see the Screenplay documentation).

## Filter by a value in a child collection

A bare `filter` stays equality on the same-named read-model property. To match rows whose child collection holds a value, say so with `matching ... contains`: a direct member of a collection of objects, or the elements of a collection of scalars.

```play excerpt
query ListTasks => TaskRow[]
  filter label LabelTitle optional matching labels.label contains label
  filter tag LabelTitle optional matching tags contains tag
```

- A bare `filter label LabelTitle` with no same-named property but a collection that could match is refused with `PLAY1199`; the message gives the `matching` replacement. Use that instead of renaming the filter or adding a duplicate property.
- The collection must be non-optional, the element or member must have the argument's scalar type, and only one member level is admitted (`PLAY1200` otherwise).
- `contains` here is exact, case-sensitive equality, not text search. An omitted optional argument or `""` leaves rows unfiltered; missing or null members never match.
- A membership-only filter is not a table search input: `search sets Query.<filter>` on it is `PLAY1178`. Search needs a text `matching` filter over `String` properties.

## Scope

| Line | Rows returned |
| --- | --- |
| (none) | The current tenant's. This is the default and is never written. |
| `scoped to identity` | Only the caller's own. |
| `scoped to global` | Across tenants. Always pair it with an `authorize` gate. |

The name is open; the runtime must enforce it. The scope is a declared promise to the reader and the target; state it whenever a query does not return the whole tenant's rows. A `scoped to` line compiles but is refused at executable binding (`PLAY0268`).

## Reads relative to the caller

For a `for me` read (the reader is always the signed-in user and never chooses a key), declare the key from the caller:

```play excerpt
query GetMyBillingProfile => CustomerProfileReadModel optional
  by userName EmailAddress from $identity.userName
```

- Only `$identity.id` and `$identity.userName` (also `$context.identity.id` and `.userName`) are admitted, on `String` parts or concepts based on `String`, in a single `by` line or in a composite `by` block of a single-instance lookup. Other sources, including claims and declared identity details, and any `from` on a graph query key are `PLAY1240`; a non-text part, such as a `Uuid` id, is `PLAY1241`.
- `filter … from <source>` and `scoped to identity` stay unadmitted (`PLAY0268`). A performer query cannot take a `by` key, key part or `filter` value `from $identity.*` or `from $context.*` (`PLAY0810`). Use a declarative query with a caller-sourced `by` key, or pass the value as an explicit caller argument.
- The evaluator fills the key before authorization and selection, ignores a request value for that part, and answers `Unauthorized` when the caller is unauthenticated or the value is missing. A policy can still compare the filled key.
- Specify it with `given caller` (`authenticated`, `userName "alice"`) and omit the part from the query's arguments.
- When the request supplies the key, keep the policy-held pattern: a policy comparing a claim with the argument.

## Authorization and availability

`authorize` on a query, its feature and its module all have to pass. A refused query returns a denial, not an empty list. A screen that binds data through the query inherits the gate.

`narrow <Policy>` evaluates a declarative policy once per row, with the row's properties as its input, so a policy `reads … by <property>` takes its key from the row. A denied row, or one with no recorded state, is dropped, never refused. Only a list can be narrowed, a query declares one `narrow` (combine conditions in the policy), and a code-bodied policy cannot narrow. It composes with `authorize`.

## Performer

Use `performer` only when a projection cannot give the required answer. Attach one `file <path>` or tagged code fence. Screenplay reports an implementation requirement with the query shape and leaves the opaque read out of executable binding; a reference specification cannot run it. Do not put `available` on a query with a performer (`PLAY1263`); put it on the slice, feature or module:

```play excerpt
slice StateView FindProducts
  available for Plus

  query FindProducts => Product[]
    performer
      file FindProducts.cs
```

Stage supplies the declared arguments and query context to the C# body:

- **Snapshot:** the body gets the current collection of its declared read model once and returns the complete result. The body can compute the answer without a projection or reducer.
- **Observable collection:** the body gets a live stream of the declared read-model collection. A projection or reducer must build that model. Transform each incoming collection into the complete query result, not deltas or individual row changes.
- **Observable single or optional:** not supported for performers. Use a snapshot performer or a declarative observable keyed lookup if the target admits it.

Use `cratis-stage-render-slice` (profile `cratis/stage`) and its language reference for host body APIs and admission checks.

## Row status tones

For a list that must show a server-computed status, such as invoices by due date, declare a `tone` block on the query. Cases are first-match, read the row's own properties and compare dates with `today`; `otherwise` is the fallback.

```play excerpt
query ListOpenInvoices => observable InvoiceSummary[]
  tone dueState
    danger "Overdue" when dueDate < today
    warning "Due today" when dueDate < today + 1 days
    otherwise success "Not due"
```

The query result gains two generated properties: `dueState` (the words) and `dueStateTone` (`danger`, `warning` or `success`). Neither is a read-model field, so never declare a tone or status property on the read model and never persist one. A row that matches no case and has no `otherwise` gets `null` for both, so add the fallback unless unmatched rows should have no status.

- Show the words with `column dueState label "Due"` in the table. The words must stay visible so the tone is never the only cue; a tone-driven table without that column warns `PLAY1185`.
- Do not write `row tone dueState when …` inside a table (`PLAY0110`); the tone belongs to the query.
- The server's calendar and clock decide `today`, in the query's calendar (below). Never compute status from browser time or store it.
- In a specification, pin `given clock` and `given time zone`, then assert `dueState` and `dueStateTone` in `then query` `result` blocks.
- A guarded action reads the generated words, with no clock comparison of its own: `enabled when item.dueState == "Overdue"`. Comparing `item.dueDate < today` there is refused (`PLAY0344`).

```play excerpt
table InvoiceSummary
  column number
  column dueState label "Due"
toolbar
  item remind action SendReminder for item
    label "Send reminder"
    enabled when item.dueState == "Overdue"
```

Executable anchor: Screenplay `Conformance/query-tones.play` (overdue, due today, future and no fallback, with deterministic `given clock`).

## Fixed clock filters

For an overdue, due-today or dormant rule, filter the rows in the query instead of writing a performer. `filter <field> <op> <clock operand>` compares a scalar row field with `today` or `now`; separate `filter` lines are ANDed and ordinary `filter <name> <Type>` arguments can sit beside them.

```play excerpt
query ListDue => observable DueRow[]
  filter dueOn < today
  filter touchedAt <= now - 7 days
```

- Only an unkeyed declarative collection query (snapshot or `observable`) declares one: not a `by` query or one with a performer.
- A `Date` field compares with `today` or `today ± N days`. A `DateTime` field compares with `now ± N` days, hours or minutes; comparing a `DateTime` with `today` is refused.
- Operators are `==`, `!=`, `<`, `<=`, `>` and `>=`, combined with `and`, `or` and parentheses. A missing or null field never matches except `field == null`.
- No value offsets (`now - graceDays days`), no arithmetic and no `date of` here. A runtime without support must refuse the form; do not fake it with a browser filter.
- In a specification, pin `given clock` and `given time zone` and assert the surviving rows in the `result` block.

## Days between two dates (preview)

`compute <field> = days from <date> to <date>` declares the whole calendar days from the first date to the second, as an `Int` worked out when the query is answered.

```play excerpt
query OverdueLoans => observable OutstandingLoan[]
  compute daysLate = days from dueDate to today
```

- It is an authoring preview: the model compiles, but execution and export refuse it with `PLAY0268`. In a model that must run, use a filter (`dueDate < today - 7 days`) or a `tone` instead.
- Each date is `today` or a scalar `Date` field of the read model, and at least one is a field. `DateTime` fields and offsets are refused (`PLAY1268`). The result is empty when either date is.
- It works on declarative collection queries and keyed `optional` queries. Show it in a table column or summary field; `filter`, `tone`, another `compute` and `item.` actions cannot read it.
- Never store the number in a read model: it is wrong the next day.

## Query calendars

A `calendar` line gives the query's tones and fixed filters one local day, instead of the application zone.

```play excerpt
query ListDue => observable DueRow[]
  calendar from $context.officeClock
  filter dueOn < today
```

- `calendar "<IANA id>"` fixes the zone. `calendar from $context.<member>` reads a member the application `context` block declares as `<name> time zone`, or the built-in `$context.timeZone`; the host supplies it and a caller never does. A missing or invalid member rejects the query as a Contract failure.
- At most one `calendar`, with no block beneath, at the same indentation as `tone` and `filter` (`PLAY1209`). `PLAY1209` also warns when the query has no clock tone or fixed filter to use it. An unknown zone or context member is an error (`PLAY0852`, `PLAY0853`).
- A specification sets the instant with `given clock` and the context zone with `given time zone`.
