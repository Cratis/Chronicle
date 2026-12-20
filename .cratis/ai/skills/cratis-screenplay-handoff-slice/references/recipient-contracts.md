<!-- cratis-ai-managed: skills/cratis-screenplay-handoff-slice/references/recipient-contracts.md -->
# UI and HTTP handoff details

Names in the examples are illustrative.

## Hand off to a UI builder

```sh
screenplay export --format ui --output screens.json
```

- The contract is `screenplay-ui/1`. `modelRevision` names the executable model its identities and routes come from. It is the full model's revision even with `--scope`, so compare it with the **full model** revision, not the excerpt's.
- Each screen has `name`, `slice`, `sliceId` and `title`, plus:
  - `data`: one entry per query it shows, with `query`, `readModel`, `many`, `by`, `fields`, `queryId`, `route` and `live`.
  - `actions`: one entry per command it issues, with `command`, `label`, `subject` (`screen` or `item`), `inputs` (each with `name`, `type` and, when a screen value fills it, `from`), `when` (the condition when an action picks one of several commands), `then` (the screen it leads to), `commandId` and `route`.
  - `navigation`: the target `screen`, its `trigger` (`link`, `row`, `action`, `button` or a behaviour trigger), the `by` value and how it `opens`.
  - `layout`: where it `fits` (`page`, `dialog`, `drawer`, `pane`, `panel`), its `template`, and its `regions` with the actions placed in each.
  - `scene`: optional renderer presentation hints.
- Use the full contract when an action or navigation leads to a screen in another slice. `--scope` keeps only the screens of that module, feature or slice, and exits 2 when it holds none. If the opening screen's action navigates to `TicketBoard` in `OpenTickets`, a contract scoped to `Opening` does not describe `TicketBoard`.
- The UI contract needs only the sources. If the model does not bind, the export still exits 0 but carries no identities or routes, and standard error says so. Treat that as an incomplete handoff.
- When a consumer reads screens from the executable model, export the ESM with `--screens` and confirm the consumer admits that artifact. Record its own `revision` separately. A UI contract screen that places an extension component lists the extensions it needs.

## Hand off to an HTTP client

```sh
screenplay export --format openapi --output helpdesk.api.json
```

Use the accepted full model when any API operation being handed off depends on another slice, even if the client is implementing just one route. For example, a scoped query can still export without its out-of-scope read model, but its response then lacks the typed `data` shape. Use `--scope` only for a self-contained selection. For the operations the client needs, record the method, path, `operationId`, `x-screenplay-kind` and `x-screenplay-id` from `paths`.

What the description holds:

- **Routes.** A route is `/api/` followed by the kebab-cased module, feature and slice names, with a dash before every upper-case letter but the first. A query route ends with the query name. A command route ends with the command name only when its slice declares more than one command.
- **Commands.** `POST <route>` takes the command inputs as a JSON body, with `operationId` `HelpDesk.Tickets.Opening.OpenTicket` and kind `command`. `POST <route>/validate` validates without running, with `operationId` `HelpDesk.Tickets.Opening.OpenTicket.Validate`, kind `validation` and the same `x-screenplay-id`.
- **Queries.** `GET` takes the `by` key and filters in the query string; a list query also takes `page`, `pageSize`, `sortBy` and `sortDirection`. An observable query carries `x-screenplay-observable` with its `transport` and `route`.
- **Authorization.** `x-screenplay-authorization` is `anonymous: true` when the model declares none; otherwise it holds the `requires` expression and the policies it names. The root `x-screenplay-policies` spells out each policy's condition.
- **Identity.** Each operation has `x-screenplay-slice`. The root `x-screenplay` holds `modelRevision`, `schemaVersion`, `routePrefix` and `includeCommandNameInRoute`. `info.version` is the same revision, which is the excerpt's revision when scoped.
- **Shapes.** Responses use the `CommandResult` (`response`) and `QueryResult` (`data`, `paging`) envelopes. An enumeration concept is an integer `enum` with its value names in `x-enum-varnames`.

These are the routes the Cratis renderer produces. What the target host actually serves is defined by its own OpenAPI. Its `operationId`s are the host's endpoint names, not Screenplay's; a .NET Arc host names them `Execute<command full type name>` and `Validate<command full type name>`. Match operations by method and route, and take `x-screenplay-id` from the Screenplay export.

Client intents on a Cratis-rendered host, which runs on Arc. A hand-built host serves what its own stack supports. Confirm each route against the host first:

| Intent | Request | Result |
| --- | --- | --- |
| Validate | `POST <command route>/validate` with the command JSON | Runs authorization and validation only. The handler does not run and nothing is recorded, even for valid input. |
| Execute | `POST <command route>` with the same JSON | Runs the handler when the command is authorized and valid. Check both the command result and the recorded outcome. |
| Read one snapshot of an observable query | `GET <query route>?waitForFirstResult=true` | One query result. Without the flag, a query with no readable current value answers `202 Accepted` with `isReady: false`. `waitForFirstResultTimeout=<seconds>` changes the 30-second wait; a timeout answers `408`. |
| Follow it live | `GET <query route>` with `Accept: text/event-stream`, or a WebSocket upgrade on the same route | Keeps delivering results. The first result alone does not prove live delivery. |

On the target, check that validation records nothing, and that execution makes the new ticket appear both in a snapshot and on an open stream.
