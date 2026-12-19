<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/elixir-structure.md -->
# Structure an Elixir module and its slices

## Contents

- Name and place a slice
- One file per slice
- Keep a module private
- Seed development
- Check the structure

Read this when adding a module or a slice to an Elixir application, or reviewing one. `Parking`, `Permits`, `Issuing`, `IssuePermit` and `PermitIssued` below are illustrative.

## Name and place a slice

A module is a folder under `lib/<app>/`; a feature is a folder in it, a sub-feature a folder in the feature, a slice a folder in that, one folder per behavior (`parking/permits/issuing/`). A feature that acts on something groups by it (`Permits`) rather than by a dotted name.

| Thing | Named as | Example |
| --- | --- | --- |
| Slice (folder) | gerund | `Issuing` |
| Command | verb | `IssuePermit`, with `use Cratis.Arc.Command, id: "issue-permit"` |
| Event | the same fact in past tense | `PermitIssued`, `id: "permit-issued"` |
| Read model | the noun it lists, in the slice that serves it | `Listing.Permit` |

- A name does not repeat its path: `Permits.Issuing`, not `Permits.IssuingPermits`. Keep the noun when the feature does not name it. Commands, events and read models keep their full names.
- No folder is named for a kind of file (`commands/`, `events/`). Namespaces mirror folders, and a view's query module is `Queries` inside its read model's module.
- An event has no product prefix, is past tense, never carries a secret, and is listed once (`Parking.Events.all/0`) for specs and the event model.
- A reactor sits with the facts it reacts to. An automation is the reactor plus the `:system` command it runs; a reactor never appends events itself, so every event has a command.
- Done when `/.cratis/event-model` (with `event_model_strict: true`) draws module, feature and slice from these names and the build refuses a view that consumes an event no slice produces.

## One file per slice

Keep a slice's command and its events in one file named for the slice, events first (their structs must exist before the command compiles), nested in the slice module:

```elixir
# lib/parking/permits/issuing/issuing.ex
defmodule Parking.Permits.Issuing do
  defmodule PermitIssued do
    use Cratis.Chronicle.Events.EventType, id: "permit-issued"

    schema do
      field :plate, :string
    end
  end

  defmodule IssuePermit do
    use Cratis.Arc.Command, id: "issue-permit"
    # schema, provide/2, handle/2
  end
end
```

- This is the Elixir form of the C# slice file (`Issuing/Issuing.cs`): the folder holds everything about the behavior and its own module is the one file named like the folder. Specs sit beside it in `for_<unit>/`, a page or dialog and its `.html.heex` beside the command that feeds it.
- Files and folders are `snake_case`, named for the module they hold. Cohesion beats small files: several modules in one file is fine when they change together; split when a module has a second reason to change.
- `id:` on every command (and event, reactor, read model) fixes its route and identity so a rename of the module moves nothing. A spec that scans the commands for a missing `id:` keeps it so.

## Keep a module private

An event-sourced module is not a library for the rest of the umbrella. Only the application that hosts it may call it, and only through what it exports. Enforce that with the compiler and a spec, not a convention:

```elixir
# lib/parking.ex
defmodule Parking do
  use Boundary, deps: [], exports: [Arc, Supervisor, Permits.Listing.Page]
end

# the host app
use Boundary, deps: [Parking]
```

- Add `{:boundary, "~> 0.10", runtime: false}` and the `:boundary` compiler; treat its warnings as errors in CI (`--warnings-as-errors`).
- A module depends on the shared app alone. A spec scans every `mix.exs` and the other apps' sources and fails when another app depends on the module or the module depends on more than `:shared`.
- Modules talk with events: if one needs another's facts it consumes the event or reads over HTTP or Chronicle, never calls its code.
- Done when a call from another app into a non-exported module is a compile warning.

## Seed development

A developer gets seeded tenants, users, audiences and data without a login or a database to prepare. Keep it in `dev/` (compiled only in `:dev` and `:test` through `elixirc_paths`, so a release never contains it):

- `Cratis.Arc.Identity.TenantsProvider` and `UsersProvider`: what `/.cratis/tenants` and `/.cratis/users` list for the Lens browser extension. Give a user the roles the policies check, a `tenant_id` claim, and one user with no role. Listing a user is not authentication.
- A `Cratis.Arc.Availability.Memory` grant for each seeded tenant's audience, started after the availability source. Where audiences follow roles, an `AudienceSource` (`grants/1`) is production code; take the roles from a configured `{module, function}` that development points at the seeded users.
- A Chronicle seeder (`seeders:` on the client) with demo events, per tenant with `Seeding.for_namespace/3`, that ends when its event source already has events so a restart never doubles the data.
- The tenant is the Chronicle namespace and arrives as a header (`x-cratis-tenant-id`); pages never set `arc_tenant`.
- Wire the dev modules from `config/runtime.exs` only in development: a production start must not reference a module that is not compiled in. Done when a fresh checkout shows seeded data with no login, and a `MIX_ENV=prod` compile contains no `Development` module.

## Check the structure

- `mix compile --warnings-as-errors` (Boundary, the event-model checks) and `mix test` with the isolation, command-name and story specs green.
- A new module copies the isolation spec and adds its tenants, users and audiences to `dev/`.
