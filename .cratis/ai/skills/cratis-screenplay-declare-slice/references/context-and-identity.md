<!-- cratis-ai-managed: skills/cratis-screenplay-declare-slice/references/context-and-identity.md -->
# Context, identity and provided values

## Contents

- The `$` namespaces
- `$context` paths
- `$identity` paths
- The `identity` block
- Provided values
- The `context` block and business time
- Environment values

Names in the examples are illustrative.

## The `$` namespaces

| Namespace | Where it is valid | Holds |
| --- | --- | --- |
| `$context.` | Commands, queries, reactions, policies, `provide` | The call being handled. |
| `$identity.` | The same places | The caller. Shorthand for `$context.identity.`. |
| `$env.` | Mappings, conditions, system settings | Deployment configuration. |
| `$strings.` | Messages, labels and titles | Localized text; see the `cratis-screenplay-model-interaction` skill. |
| `$eventSourceId`, `$eventContext.`, `$causedBy.` | Projections only | Metadata of the event being projected. |

Projection metadata and command context are different namespaces; neither falls back to the other.

## `$context` paths

| Path | Value |
| --- | --- |
| `$context.command.<property>` | A property of the command being handled. |
| `$context.arguments.<name>` | A parameter of the query being answered. |
| `$context.tenant` | The tenant. |
| `$context.occurred` | When the call was received. |
| `$context.causedBy.subject`, `.name`, `.userName` | The identity recorded as the cause. |
| `$context.causation.type` | What kind of cause started the call. |
| `$context.identity.…` | The caller; the same members as `$identity`. |
| `$context.<provided name>` | A value declared with `provide`. |

An unknown path warns (`PLAY0153`). In `produces` mappings only `occurred`, `causedBy` and the three caller name fields bind executably; see Mapping sources in [commands.md](commands.md).

## `$identity` paths

`id`, `name`, `userName`, `isAuthenticated`, `roles`, `claims.<name>`, and every detail declared in the `identity` block. A detail is reachable as `$identity.<detail>` only, not as `$context.identity.<detail>`, and cannot reuse a built-in name. An undeclared `$identity` property warns (`PLAY0155`).

## The `identity` block

Declares what the application knows about a caller beyond the built-in members. At most one block in the model, at the application root.

```play excerpt
identity
  employeeId EmployeeId from claim "employee_id"
  department String optional from claim "department"
  team       Team optional from query MyTeam by $identity.id
```

| Source | Form |
| --- | --- |
| Claim | `<name> <Type> from claim "<claim>"` |
| Query | `<name> <Type> optional from query <Query> by <expr>`; the query is declarative, takes a key and returns one result. |
| Code | The typed line followed by one `file <path>` or one fenced block. |

Each detail has a name, a type and exactly one source; a missing or combined source is an error. Claim and query sources have no body, and the declaration takes no refresh or cache directive: the host decides. The block selects ESM v81, even if no command reads it.

A detail is authoring shape and event-mapping input only. It never decides access: a policy condition, fixed row filter, availability gate or `provide` source that reads one is `PLAY1237` (use a token claim). Other executable reads, such as conditions, tags, query parameters or reactions, report `PLAY0268`.

A command records a scalar detail in an event mapping:

```play excerpt
produces ProjectRegistered
  for projectId
  department = $identity.department
```

The detail type must fit the event property: an optional detail needs an optional property. For an anonymous caller or a missing claim the detail is absent: an optional property stays absent and a required one rejects the command. The reference evaluator reads claim details from the caller; a mapping that reads a code or `file` detail is reported unsupported. A query detail's row and member paths are not admitted in a mapping in v81 (`PLAY0268`).

A host that cannot resolve details per request, as the caller, must refuse the model. In Stage, both the sandbox and the rendered application resolve a detail from a claim on the authenticated caller, never from command input:

- **Values:** repeated copies of the same value count as one. Different values for one claim, or a value that does not fit the type, refuse the command even when the property is optional. In a rendered application a date-time claim needs an offset or `Z`, a whole number must fit 64 bits, and a detail typed as an enum concept is refused.
- **Sources:** a detail from the role claim type (`ClaimTypes.Role`), a query, code or a file is refused (`STAGE-ESM-016`).
- **No caller:** a reaction, state entry or workflow action has none. Rendering refuses one that reaches such a command (`STAGE-ESM-016` for reactions, `STAGE-LIFECYCLE-010` for the others). The sandbox runs it unauthenticated, so every detail is absent.
- **Specifications:** the generated specification uses the claims of `given caller`. Expect events, an error or a denial; rendering refuses one that expects a response, read model or query, or whose events trigger a reaction.

The Stage release a CLI bundles can predate this. `STAGE-ESM-016` on a plain claim detail then means the bundled Stage is too old, not that the model is wrong.

## Provided values

`provide` adds a named, typed value to `$context` for everything beneath the level where it is written: application root, module, feature or slice.

```play
concept DepotId : Uuid

module Fleet
  provide region String from "Nordics"
  provide depot Depot optional from host

  feature Vehicles
    slice StateView Depots
      readmodel Depot
        id   DepotId key
        name String

      projection DepotProjection => Depot
        from DepotOpened
          id   = $eventSourceId
          name = name

      event DepotOpened
        name String

      query DepotByKey => Depot optional
        by id DepotId

    slice StateView DepotVehicles
      provide depot Depot optional from query DepotByKey by $context.arguments.depotId

      readmodel DepotActivity
        depotId DepotId key
        parked  Int

      projection DepotActivityProjection => DepotActivity
        from VehicleParked
          depotId = $eventSourceId
          count parked

      event VehicleParked

      query ActivityByDepot => DepotActivity optional
        by depotId DepotId
```

| Source | Meaning |
| --- | --- |
| `from "<literal>"` or `from <expr>` | A constant or another context path. |
| `from host` | The running application supplies it. |
| `from query <Query> [by <expr>]` | Looked up per call. |
| `file` or fenced block under the line | Computed in code. |

- The nearest declaration wins; an override keeps the type.
- `tenant`, `identity`, `causedBy`, `causation`, `occurred`, `audiences`, `command` and `arguments` are reserved names.
- Provided values may not read each other in a cycle.

In the example, the query's `depotId` argument is what `$context.arguments.depotId` reads, and `DepotByKey` receives it as its `id`. Use a provided value for something many slices need about the current call, such as the selected site or plan, instead of repeating a read in every command.

## The `context` block and business time

```play
time zone "Europe/Oslo"

context
  officeClock time zone
```

The application `time zone` is the default zone for `today` and `now`. A `context` member declared `time zone` is a per-call zone the host supplies; a command selects it with `calendar from $context.officeClock`. Use it when different tenants or sites keep different business days.

## Environment values

`$env.<NAME>` names a value the deployment supplies. `screenplay environment` lists every key a model needs and marks which are secrets. Keep credentials out of the model: declare `secret <Name>` at the application root and bind a system setting to it.
