<!-- cratis-ai-managed: skills/cratis-application-growth/references/elixir.md -->
# Growing a Cratis application in Elixir

Pin persisted names before moving or renaming modules. For example, preserve `id: "ParcelScanned"` on an event module before renaming it to `ShipmentScanned` if `ParcelScanned` is the registered ID. Verify that old events still deserialize and no new ID was introduced.

## Identity pinning and naming policy

- `use Cratis.Chronicle.Events.EventType, id: ..., generation: ...` pins the schema identity. `public: true` declares a public contract, not a publication operation. For cross-store delivery use `Cratis.Chronicle.EventStoreSubscriptions.subscribe` and target the producer's inbox explicitly rather than inferring a C# assembly origin.
- Set `id:` for reactors, reducers and declarative projections. Derived defaults use the full module path for reactors, reducers and projections (`MyApp.Shipping.Forward` → `"my-app-shipping-forward"`) and the last segment for event types and read models; the casing is the compile-time `config :cratis_chronicle, :ids` (kebab by default). Renaming or moving a module changes a derived ID, so pin `id:` first; `mix chronicle.ids --otp-app my_app` lists each ID and whether it is pinned.
- `passive: true` on a declarative projection chooses on-demand evaluation instead of background maintenance. `active: false` on a reducer only stops maintenance: ordinary reads return the stored instance (usually none), so fold it with `DecisionReads`. Do not use these options or a reactor's `start_at_tail: true` to mask lost progress after a rename.
- A read model's `id:` pins its registered identifier independently of the observer ID. Inspect the resulting definition and actual sink; do not use the C# naming-policy API.

## Identity drift and orphan observers

- Run `mix chronicle.discover --otp-app my_app` to inspect declarations. Include the right OTP application or explicitly compose artifacts across packages, and compare with the running store.
- Set `drift_policy: :warn` to log and continue, `:ignore` to skip the check, or `:fail` to refuse registration on warning-level findings (reactor and event contract). Reducer/projection findings are informational. `:fail` also refuses registration if the check cannot complete; `:warn` logs and continues. Drift can detect changed event schema at the same generation and missing observers or changed handled events; it is not proof of a safe rename.
- Check `Cratis.Chronicle.Client.await_registration` for the outcome and `Cratis.Chronicle.Client.identity_drift` for findings. Inventory and remove confirmed orphans through Chronicle MCP, Workbench, the CLI, or `Cratis.Chronicle.Observers.get_all/1` and `Cratis.Chronicle.Observers.remove/2` (pass `event_sequence_id:`), using the right store and sequence.

## Slice location and routes

`Cratis.Arc.Application` options `route_prefix` and `segments_to_skip` influence conventional HTTP paths; skipping module segments also changes slice location and proxy folders. A kebab-case command `id:` pins the final route segment, not the module-derived namespace or generated class name. Preserve the skipped/effective prefix where appropriate; if a namespace move must expose both URLs, use an authenticated, authorized compatibility route or ingress rewrite and verify both clients and validation. Regenerate proxies after the move and exercise observable queries as well as HTTP.

Introspection can be `:authenticated`, `:anonymous` or disabled (`false`); this does not change `/.cratis/me`. Keep discovery authenticated or disabled on public hosts.

## Discovery and dependency injection

Arc scans its `otp_app` or accepts an explicit `artifacts` module list. Update the selected modules during extraction and ensure the owning application is started. Not supported in this SDK: C# same-namespace DI conventions, assembly slice attributes, MSBuild controls or endpoint groups — wire owned interfaces through explicit behaviours, supervised services and configuration; isolate private routes in the host or ingress.
