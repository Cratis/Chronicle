<!-- cratis-ai-managed: skills/cratis-chronicle-evolve-event/references/elixir.md -->
# Evolve an event in Elixir

## Declare the endpoints and edge

Names are illustrative. Keep the deployed ID on the current module. `generation_for:` takes the ID from that module and requires an explicit `generation:`; do not combine it with `id:`. If both modules instead declare explicit IDs, the IDs must match.

```elixir
defmodule ParcelRouted do
  use Cratis.Chronicle.Events.EventType, id: "parcel-routed", generation: 2
  schema do
    field :route, :string
  end
end

defmodule ParcelRoutedV1 do
  use Cratis.Chronicle.Events.EventType, generation_for: ParcelRouted, generation: 1
  schema do
    field :lane, :string
  end
end

defmodule ParcelRouteMigration do
  use Cratis.Chronicle.Events.Migration, from: ParcelRoutedV1, to: ParcelRouted
  alias Cratis.Chronicle.Events.MigrationBuilder, as: B

  @impl true
  def upcast(b), do: B.rename_property(b, :lane, :route)

  @impl true
  def downcast(b), do: B.rename_property(b, :route, :lane)
end
```

The callbacks return builders, not payloads. The source generation in the recipe defaults to 1, the target to source + 1; they are not inferred from struct fields. For the next edge use `from: {ParcelRoutedV2, generation: 2}, to: ParcelRouted` after retaining the generation-2 shape and advancing the current module. Update the first recipe to point to the retained V2 module. An explicit `to: {Module, generation: n}` must still be adjacent.

## Choose property operations

Use the builder alias above. Pipe the returned builder into the next operation. Atom names and underscore-containing strings are normalized to camel case; for nested paths pass serialized strings such as `"destination.routeCode"`. A second declaration for one target replaces the first.

- **Pass through:** `def downcast(b), do: b` when no mapping is needed. `B.copy_property(b, :parcel_id)` is also a no-op.
- **Rename or copy:** `B.copy_property(b, :lane, :route)` and `B.renamed_from(b, :route, :lane)` produce the same rule as the upcast above; only `renamed_from` puts the target first.
- **Constant:** `B.default_value(b, :transport, "rail")` (alias `B.set_property(b, :transport, "rail")`) only if all affected historical journeys were by rail.
- **Split:** `b |> B.split_property(:lane, :region, "/", 0) |> B.split_property(:lane, :local_code, "/", 1)` selects zero-based parts. Verify the delimiter contract on stored values.
- **Combine:** `B.combine_properties(b, [:region, :local_code], :lane, "/")` restores the ordered string. Extra delimiters may make the round trip lossy.

Inspect a declaration without a kernel using `ParcelRouteMigration.upcast(B.new()) |> B.to_map()` (or `B.to_json()`). This tests the recipe, not its execution.

## Register both generations

With discovery enabled, include both structs and the migration in the scanned application; inspect `mix chronicle.discover`. For explicit registration supply these options on the supervised `Cratis.Chronicle.Client` alongside its connection string and event store:

```elixir
[discover: false, event_types: [ParcelRoutedV1, ParcelRouted],
 migrations: [ParcelRouteMigration], strict_validation: true]
```

`strict_validation: true` raises on duplicate identity/generation or duplicate migrators instead of logging and continuing. For a preflight, `Cratis.Chronicle.Events.EventTypes.validate!([ParcelRoutedV1, ParcelRouted], [ParcelRouteMigration])` runs those checks. Separately, `drift_policy: :fail` blocks registration on warning-level drift or an indeterminate drift check; `:warn` logs and continues, `:ignore` skips it. Wait for `:ok = Cratis.Chronicle.Client.await_registration()` (pass the client name if named), then verify a historical payload after backfill.

## Verify delivery

Compatibility delivery is the client default. To pin all reactors and reducers use client option `event_generation_delivery: :pinned`; to override one, set `generation_delivery: :pinned` or `:compatibility` on its `use` declaration. For example, in a reactor:

```elixir
use Cratis.Chronicle.Reactors.Reactor, generation_delivery: :pinned

@impl true
def handle(%ParcelRoutedV1{}, _context), do: :ok
```

Keep one generation per ID in a pinned observer; handling two generations of one ID raises `Cratis.Chronicle.Observers.MultipleGenerationsOfEventTypeInObserver`. In a test store append `%ParcelRouted{route: "N7"}` and assert the handler receives `%ParcelRoutedV1{lane: "N7"}` with `context.appended_generation == 2`. Test catch-up as well as live delivery.

If a transformed field is protected, retain the applicable declarations on *both* endpoint modules, e.g. `field :recipient_name, :string, pii: true` on the shape containing that field or `field :access_code, :string, encrypted: {:subject, "Delivery access code"}` for a subject-encrypted code. Preserve the event's subject declaration (`subject: :recipient_id` if that field identifies the subject). A rename does not itself declare the target protected.

## Not supported in this SDK

- **Directional or bidirectional value tables:** the builder has neither operation. Have a capable SDK own registration of the shared recipe; do not substitute a constant for a lookup or put translation code inside the callbacks.
- **Optional full generation-chain validation switch:** strict validation checks duplicates, not chain completeness. Inventory every adjacent pair, check kernel registration, and exercise each direction with serialized fixtures.
