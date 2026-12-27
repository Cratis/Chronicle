<!-- cratis-ai-managed: skills/cratis-arc-generate-proxies/references/elixir.md -->
# Generate TypeScript proxies from a Mix application

Use the `:cratis_arc` dependency in the owning Mix project. The consumer needs TypeScript with decorator support and the `@cratis/arc`, `@cratis/arc.react` and `@cratis/fundamentals` packages. Names below are illustrative.

## Generate before checking the frontend

Use the same application module as the host. Arc scans compiled modules in its `otp_app` for descriptors; it does not scan the frontend or infer operations from Phoenix routes.

```elixir
defmodule Venue.Arc do
  use Cratis.Arc.Application, otp_app: :venue
end
```

Set `arc: [application: Venue.Arc]` in the keyword list returned by `project/0` in `mix.exs`. From the backend project, make this an explicit frontend build step:

```sh
mix arc.gen.proxies --output assets/src/arc
```

For instance, a `Venue.Rooms.Booking.ReserveRoom` command produces `assets/src/arc/Rooms/Booking/ReserveRoom.ts` with the default namespace layout. Import it from that folder's `index.ts` and type-check the frontend. To verify committed output **instead of updating it**, run `mix arc.gen.proxies --output assets/src/arc --check` from a clean checkout. A pending proxy write or removal fails the check, as does drift in a configured availability tree. Keep the `:arc` compiler **out of the check configuration**: the task runs `compile` before comparing, so that compiler could otherwise repair the drift first.

## Inputs, routing and publication controls

- **Application:** `--application Venue.Arc` overrides `arc[:application]`. To replace automatic discovery, add e.g. `artifacts: [Venue.Rooms.Booking.ReserveRoom, Venue.Rooms.Listing.Room]` to `use Cratis.Arc.Application`. Supply the complete intended set; this changes the host's discovery too.
- **Routing:** on the application, `route_prefix: "operations"` replaces `"api"`; `segments_to_skip: 2` drops two leading module segments instead of one. This count affects routes, slice identity and namespace output folders together. Fix the shared application configuration for a route mismatch, not the generated class.
- **Automatic build (alternative):** when not using the event-model compiler, set `compilers: Mix.compilers() ++ [:arc]` and `arc: [application: Venue.Arc, output: "assets/src/arc"]`. The compiler runs after compilation, including Phoenix code reloads. Omit `:arc` to disable automatic publication; without either required config value the compiler quietly does nothing. The explicit task accepts `--output` in place of configured output.
- **Event-model compiler:** `:arc_event_model` also consumes `arc[:output]` and cleans its own output directory. With it enabled, **omit the shared output setting** so event-model files stay in `priv/cratis/event_model`; pass the proxy directory explicitly to `mix arc.gen.proxies`. Never share either writer's directory with the other.
- **Co-location:** for a frontend that resolves packages from the feature directories, `mix arc.gen.proxies --layout colocated --output lib` writes proxies beside source modules under `lib`, falling back to namespace layout for modules outside that root. Or set `layout: :colocated` in `arc:`. It changes imports and paths, not routes.
- **Stale files:** by default generation removes obsolete marked TypeScript files and prunes empty directories after removals. To keep them, pass `--no-remove-stale` to the task or set `remove_stale: false` for the compiler. The explicit task does **not** inherit that compiler setting. Use the same flag for the corresponding check.
- **Write safety:** source/hash markers identify generated files; identical files are left untouched. A handwritten `index.ts` receives missing exports, not a replacement (maintain its obsolete exports yourself). Other unmarked destination files block generation. Move the conflicting handwritten file; if two artifacts map to the same path, disambiguate their names or folders.

## Inspect the generated contract

- Command: `ReserveRoom.use()` returns the command, set-values and clear-values functions. Inspect the generated payload interface, response type from the command declaration, route, roles and property descriptors. Declared docs flow into the client.
- Query: `AvailableRooms.use()` on a parameterless snapshot collection returns result, perform and sorting setter; an observable collection instead returns result and sorting setter. `when(condition)` gates execution; `useSuspense` suspends while loading. Collection proxies add sorting helpers, `useWithPaging` and `useSuspenseWithPaging`; only observable collections add `useChangeStream`. Single-result queries do not gain paging. Declared query parameters become typed arguments.
- Validation: inspectors can read the generated validator on commands and parameterized queries with projectable rules. String rules include required, length, email and pattern checks; number projection is limited to lower/upper bounds. Never substitute these checks for server validation.
- Slice and availability: read `ReserveRoom.sliceLocation` for module, feature and slice, and `ReserveRoom.part` for part identity; queries also expose both. Do not derive identity from the output path.
- Models: command field and response types, query models and parameter types, their reachable schemas and the identity provider's declared details type are roots for generation. Model classes use `@field` metadata for hydration. Query model field types come from the model's Chronicle `schema` (`field :id, :uuid`). `:uuid` maps to `Guid`, `:date` to `DateOnly`, `:datetime` to `Date`, concepts to their primitive; lists (including nested lists), declared enums and `{:one_of, modules}` preserve collection or union shape.

## Programmatic build tooling

```elixir
alias Cratis.Arc.ProxyGenerator
artifacts = ProxyGenerator.render(Venue.Arc) # path, source and body; no writes
{:ok, plan} = ProxyGenerator.generate(Venue.Arc, output: "assets/src/arc", dry_run: true)
```

`plan.written`, `plan.unchanged` and `plan.removed` are relative paths. Omit `dry_run` to apply the plan; handle `{:error, messages}` for overwrite conflicts. Rendering rejects unsafe paths and duplicate destinations. To mirror source folders into a different tree, pass `layout: :colocated, root: "lib", output: "assets/src/features"` to `generate/2` (or to `render/2` for paths only); `root` otherwise defaults to the output directory in colocated mode.

## Not supported in this SDK

- No disabled notice switch, incremental state file, independent watch task or polling controls. Omit the compiler, rerun the explicit task, or use Phoenix reload as appropriate.
- No separate logical namespace, namespace redirects, independent layout trim, operation-name omission, generator query-method switch or endpoint group filter. Use the owning application's descriptors and routing options.
- No source-file bundling, filename suffix, index suppression, custom header or import-extension switch. Consume the emitted modules in a compatible frontend; use a separate handwritten entry point when needed.
- No custom client type/package mappings, type/namespace exclusion filters, arbitrary extra roots, model-interface mode or concept subclass switch. Declare accurate backend types and adapt generated classes at the consumer boundary.
- No framework-free mode, generator response override or client-profile check. Declare the response on the command and type-check against the actual React client packages; a different client can consume the service contract directly.
- `--availability-tree FILE` (or `arc: [availability_tree: ...]`) also writes the availability tree; `Cratis.Arc.Availability.Manifest.to_json/1` returns the availability manifest as JSON.
- No manifest input, inferred server module/client-only inference, server metadata drift check, validation projection report, adapter publication, endpoint-options resource or API-description/Screenplay companion switches. Generate from compiled application descriptors, inspect the emitted validators and part identities, and use `--check` for proxy and configured availability-tree drift only.
