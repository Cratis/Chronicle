<!-- cratis-ai-managed: skills/cratis-application-growth/references/csharp.md -->
# Growing a Cratis application in C#

## Contents

- Prerequisites
- What a move changes
- Identity pinning
- Naming policy
- Identity drift
- Orphan observers
- Slice location and routes
- Discovery
- Dependency injection
- Not supported in this SDK

## Prerequisites

- Chronicle client (`Cratis.Chronicle`, or Arc's `AddCratis`), Arc for routes/proxies, Cratis Fundamentals for naming policies and DI conventions. Options bind from `Cratis:Chronicle` and `Cratis:Arc`.
- Chronicle attributes live in `Cratis.Chronicle.Events`, `.Reactors`, `.Reducers`, `.Projections`; drift types in `Cratis.Chronicle.Discovery`; observer removal in `Cratis.Chronicle.Observation`; `[ReadModelName]` in `Cratis.ReadModels`; naming policies in `Cratis.Serialization`; DI markers in `Cratis.DependencyInjection`; Arc markers in `Cratis.Arc`, `Cratis.Arc.Slices`, `Cratis.Arc.Queries.ModelBound`.

## What a move changes

| Artifact | Default identity | Namespace move changes it? | Class rename changes it? | Pin with |
|---|---|---|---|---|
| Event type | simple type name | no | yes | `[EventType("id")]` |
| Reactor | full type name | yes | yes | `[Reactor("id")]` |
| Reducer | full type name | yes | yes | `[Reducer("id")]` |
| Projection (`IProjectionFor<T>`) | full type name of the projection class | yes | yes | `[Projection("id")]` on the class |
| Model-bound projection | full type name of the read model | yes | yes | `[Projection("id")]` on the read model |
| Read-model identifier | full name of the model type | yes | yes | Keep the model type identity |
| Read-model container | pluralized type name (policy) | only with a namespace-sensitive policy | yes | `[ReadModelName("name")]` or fluent projection `.ContainerName("name")` |
| Arc route | namespace segments + type/method name | yes | yes | `[Path("/api/...")]` |
| Proxy file folder | namespace segments | yes | file name only | `NamespaceRoot`, `CratisProxiesSegmentsToSkip` |
| Convention DI binding | `IName`→`Name` in the same namespace | breaks if the pair splits | breaks | keep the pair together or register explicitly |

The observer ID, read-model identifier and container are independent. When the full model type name must change, plan the new definition and verify the successor against historical events and the chosen sink. Full-set registration can retire the old projection across namespaces without deleting its data. A successor projection sharing the container can get a replay recommendation; apply and verify the replay as needed. Do not expect this to rebuild a successor reducer. For an intentional container-only change, coordinate readers/writers and explicitly update the definition (`UpdateDefinition` in Workbench when saving an existing model); deploy matching declarations. This changes routing metadata, not rows or table names. Ordinary registration refuses a different container for the same identifier with `FailedPrecondition`, even when the names differ only in case (such as after switching naming policy). If any container conflicts, Chronicle rejects the entire read-model registration batch before applying any of its definitions, so none of them is registered or updated. Dropping or renaming collections does not help: the check compares against the stored definition. Clients declaring the old container after the update are refused too. Migrate/rebuild separately before cutting readers over.

## Identity pinning

Pin to the value already stored (read it from the store or the discovery report), then move in a later deployment.

```csharp
// Before moving MyApp.Billing.Invoices → MyApp.Finance.Invoicing
[EventType("InvoiceIssued")]
public record InvoiceIssued(InvoiceId Invoice, decimal Amount);

[Reactor("MyApp.Billing.Invoices.InvoiceMailer")]
public class InvoiceMailer : IReactor { /* ... */ }

[Reducer("MyApp.Billing.Invoices.InvoiceTotalsReducer")]
public class InvoiceTotalsReducer : IReducerFor<InvoiceTotals> { /* ... */ }

[Projection("MyApp.Billing.Invoices.InvoiceListProjection")]
public class InvoiceListProjection : IProjectionFor<InvoiceListItem> { /* ... */ }

[ReadModelName("InvoiceListItems")]
public record InvoiceListItem(InvoiceId Id, decimal Amount);
```

- `[EventType(id, generation)]`: generation defaults to the first; change it only for contract evolution (`cratis-chronicle-evolve-event`). `[Tombstone]` is obsolete and has no effect; mark a closing event type with `[ClosesStream]` instead.
- `[Reactor(id, eventSequence)]` selects a sequence; `[EventSequence]` or `[EventLog]` on the reactor overrides the sequence argument. A reactor-level `[EventStore]` instead selects the foreign store's inbox or the connected store's event log. Do not combine it with explicit sequence settings. Changing sequence changes progress and `ReactorDelivery.Id` used for receipts. Keep store and namespace stable too.
- `[Reactor(id, effectEpoch: ...)]` (also with `eventSequence`) starts a new returned-event idempotency key space without changing `ReactorDelivery.Id`. Keep the epoch for retries/replays; increase only to deliberately allow new output for the same historical input. External effects still need their own duplicate protection.
- `[OnceOnly]` on a reactor prevents replay; on a handler it skips only that handler during replay. Neither prevents initial catch-up after an ID change.
- `[StartAtTail]` makes a new reactor begin with future events; it neither resets an existing position nor prevents replay. Do not use it to hide lost progress.
- `[Reducer(id, eventSequence, isActive)]` pins identity, selects the input, or disables active maintenance. As on reactors, `[EventSequence]`/`[EventLog]` overrides the argument. A type-level `[EventStore]` selects the foreign store's inbox or the connected store's event log instead of explicit sequence settings. Use `[Passive]` for a read model deliberately reconstructed on by-key reads; disabling activity alone does not choose the model's read mode.
- `[Projection(id, eventSequence)]` pins the observer, independently of the definition's read-model identifier, and can select a different input stream.
- `[ReadModelName]` pins the container under the built-in naming policies. A fluent projection's `.ContainerName("...")` overrides the policy, not the model identifier; reducers have no equivalent fluent override.
- `[EventStore("billing")]` on a contract or assembly declares public origin (type wins). With event-type-based inference, a single remote origin routes reactors, reducers and both model-bound and fluent projections to that inbox. A local origin or no origin selects the event log. On the producer, explicitly select the outbox when observing local publications. Split observers that require multiple source sequences; origin alone does not publish.
- `[Public]` declares a public contract without naming an origin. Neither declaration means private when there is no explicit registration. The kernel rejects public appends to the log and private appends to the outbox, including batches; inspect failed append results.
- `[PublishTo(sequence)]` chooses a nondefault sequence for a projection/reducer event target; publication otherwise targets the outbox. It cannot target the log, redirect arbitrary appends or emit anything by itself.

Explicit registration can supply the same ids instead of attributes, in `ChronicleOptions.ExplicitArtifacts` (before the client connects):

```csharp
builder.AddCratisChronicle(configureOptions: options => options.ExplicitArtifacts
    .RegisterEventType<InvoiceIssued>(e => e.WithId("InvoiceIssued"))
    .RegisterReactor<InvoiceMailer>(new ReactorId("MyApp.Billing.Invoices.InvoiceMailer"))
    .RegisterReducer<InvoiceTotalsReducer>(new ReducerId("MyApp.Billing.Invoices.InvoiceTotalsReducer")));
```

Event registration options: `WithId` pins a stored ID; `Generation` selects a schema generation; `Public`/`Private` explicitly set visibility; `ForEventStore` declares origin; `PublishTo` declares a publication destination. Conflicting explicit and attribute declarations fail with `ConflictingArtifactDeclaration`; use one source of truth.

## Naming policy

Set once at startup through the Chronicle builder; default is `DefaultNamingPolicy` (type name, pluralized, properties unchanged).

```csharp
builder.AddCratis(configureChronicleBuilder: chronicle => chronicle.WithCamelCaseNamingPolicy());
// or: chronicle.NamingPolicy = new DefaultNamingPolicy(pluralizeReadModelNames: false);
```

- `DefaultNamingPolicy(pluralizeReadModelNames)` - pluralized type name.
- `CamelCaseNamingPolicy(pluralizeReadModelNames)` - camel-cased container and property names.
- `NamespacedNamingPolicy(segmentsToSkip, separator, prefix, camelCase, pluralizeReadModelNames)` builds `prefix` + camel-cased namespace segments after skipping, joined by `separator` + `-` + model name. Change `segmentsToSkip` to omit a technical prefix, `separator` to join namespace segments, `prefix` to qualify all containers, `camelCase` to case the model name and properties, or `pluralizeReadModelNames` to turn off pluralization. An effective namespace change can change the container unless explicitly pinned.
- MongoDB in Arc has its own policy (`WithMongoDB(configureMongoDB: m => m.WithCamelCaseNamingPolicy())` or `.WithNamingPolicy(policy)`); keep it identical to Chronicle's or the app reads a different collection than Chronicle writes.

Do not change naming policies during a structural move. Pinning a container does not preserve property names changed by a property naming policy; migrate and verify readers and stored state before changing policy on live data.

## Identity drift

`ChronicleOptions.ArtifactIdentityDrift` (`Warn` default, `Fail`, `Ignore`), bindable as `Cratis:Chronicle:ArtifactIdentityDrift`.

```json
{ "Cratis": { "Chronicle": { "ArtifactIdentityDrift": "Fail" } } }
```

- The pre-registration check looks for a new observer ID with the same short name and kind as a missing stored candidate, or a new event type ID with a unique stored schema match. A projection candidate can still have its kernel subscription; reactor/reducer candidates must be unsubscribed. These findings are not a removal authorization.
- `Fail` throws `ArtifactIdentityDriftDetected` before anything registers, only for reactor or event type findings; reducer and projection findings never fail. It is not retried. A store snapshot that cannot be read (5-second limit) skips the check even under `Fail`.
- Read results: `await eventStore.WaitForRegistration()` returns `RegistrationOutcome` with `IdentityDrift` (each `ArtifactIdentityDrift(Kind, PreviousId, CurrentId)`), `IsSuccess`, `Failure`, `Failures`. `eventStore.Registration` holds the latest outcome.
- Discovery report: `eventStore.Discovery` (`DiscoveryReport`) lists `DiscoveredArtifact(Kind, Id, ClrType)`; use `OfKind(ArtifactKind.Reactor)` / `CountOf(...)`. For `ReadModel` the id is the container name.
- Heuristic: a class rename that also changes its short name is not detected for observers; treat a clean report as evidence, not proof.

## Orphan observers

`eventStore.Observers.GetAll()` lists observers in the current namespace (`ObserverInformation`: `Id`, `Type`, `RunningState`, positions, `HandledEventCount`). `eventStore.Observers.Remove(observerId)` returns `ObserverRemovalResult` (`Outcome`, `BlockingNamespace`, `IsRemoved`). Removal is store-wide and leaves model data. Running or subscribed reactors/reducers block removal in any namespace. Projections are blocked by a connected declaration (or kernel ownership), not by a kernel subscription alone. For an unintended rename, restore the old ID instead of removing it.

## Slice location and routes

Conventional route: `/{RoutePrefix}/{namespace segments after SegmentsToSkipForRoute, kebab-case}/{command name or query method name}`, lowercased. Pin a URL across a move:

```csharp
[Path("/api/billing/invoices/issue")]           // command type, read model or query method
public record IssueInvoice(InvoiceId Invoice) { /* Handle() ... */ }
```

- `[Path]` is used verbatim (no prefix, not lowercased); a query method's `[Path]` beats its read model's; a command's is not inherited; no route templates on commands; do not end with `/` (validation appends `/validate`). The proxy generator honours it too.
- Host options `ArcOptions.GeneratedApis` (`Cratis:Arc:GeneratedApis`): `RoutePrefix`, `SegmentsToSkipForRoute`, `IncludeCommandNameInRoute`, `IncludeQueryNameInRoute`. Match the generator's `CratisProxiesApiPrefix`, `CratisProxiesSegmentsToSkip`, and inverse `CratisProxiesSkipCommandNameInRoute` / `CratisProxiesSkipQueryNameInRoute`. Disabling a name suffix omits it only if there is one endpoint of that kind in the namespace after skipping; peers, including explicit-path endpoints, restore names. Adding or moving one endpoint can change its neighbors' URLs.
- Slice location (module/feature/slice, used by `/.cratis/structure`, `CommandContext.SliceLocation`, `QueryContext.SliceLocation`) and proxy folders come from MSBuild:

```xml
<PropertyGroup>
  <CratisProxiesSegmentsToSkip>1</CratisProxiesSegmentsToSkip>
</PropertyGroup>
<ItemGroup>
  <NamespaceRoot Include="features" Namespace="MyApp.Features" Folder="features" />
  <ExcludeNamespace Include="internal" Namespace="MyApp.Internal*" />
  <AssemblyToPackageMapping Include="shared" Assembly="MyApp.Shared" Package="@myapp/shared" />
</ItemGroup>
```

- The build emits `[assembly: SliceNamespaceRoot("...")]` (repeatable; longest match wins) and `[assembly: SliceNamespaceSegmentsToSkip(n)]`; declare them by hand only when `GenerateAssemblyInfo` is false. Namespace roots affect folders and slice location, never routes.
- `ExcludeType` / `ExcludeNamespace` (`*` matches dots too) keep types out of proxies without unmapping endpoints.
- `CratisProxiesLibraryMode=true` also generates a library's public models that no endpoint references; `AssemblyToPackageMapping` imports an extracted assembly's models from its npm package instead of regenerating them.
- Endpoint groups require ASP.NET Core. Put `[EndpointGroup("admin")]` on a command, read model, query method, MVC controller/action or assembly (method beats type beats assembly). Bind a separate private server listener, then assign its local port using `ArcOptions.EndpointGroups.Assign("admin", 5005)` or `EndpointGroups.Ports`. Assignment never binds a listener. A missing assignment or assigning all listeners to groups stops startup. Do not forward public traffic to private ports; group membership is not authorization. Protect commands and queries with policies and test grouped calls and observable subscriptions on both ports: not found on public, available only to permitted callers on private. A `Host` header does not select a group; manually mapped endpoints do not follow group rules.
- `SetRoutePrefix` / `RoutePrefixes` overrides only group-generated routes, not `[Path]`, MVC routes or observation hubs. `ServeDefaultGroupOnGroupPorts` opts into default endpoints on group ports. Grouped operations are absent from OpenAPI and introspection. `CratisProxiesEndpointGroup` (generator `--endpoint-group`) selects a single group; match `CratisProxiesApiPrefix` (`--api-prefix`) and the internal client base URL. Hubs are reachable on both ports, but subscriptions are group-filtered.
- `GET /.cratis/structure` inventories discoverable public slices, excluding grouped and discovery-excluded operations. `ArcOptions.Introspection.Enabled` maps or removes command/query/structure catalogs; `IdentityDiscovery` separately controls users, tenants and identity schema (not `/.cratis/me`). `RequireAuthentication` overrides Development-anonymous/else-authenticated behavior; explicit enforcement without a capable auth host fails startup, while implicit enforcement can leave endpoints unmapped. `Roles` is a comma-separated any-of restriction; it requires auth and cannot be combined with `RequireAuthentication=false`. Only enable `ArcOptions.TrustForwardedIdentityHeaders` behind trusted ingress; it affects all requests, not just discovery.
- For MCP tools, preserve the explicit name and description with `[ExposeOverMcp(name, Description = "...")]` or the `WithMcp` builder's `Expose<TCommand>` / `ExposeQuery<TReadModel>` registration. Update the query method reference when moving it. Recheck the tool manifest, scopes, authorization and an actual call; an unchanged HTTP URL is not evidence of MCP compatibility.

## Discovery

- Artifacts are found by compile-time generated type discovery: each assembly needs the Fundamentals generator, which arrives with any Cratis package reference. A new project that holds artifacts must reference a Cratis package and be referenced by the host.
- Check it: inject `ITypes` (`Cratis.Types`) and read `DiscoveryMode` and `Assemblies`; confirm the new assembly is listed and the Chronicle discovery report still shows the same ids.
- `PackageReferencedAssemblies.Instance.AddAssemblyPrefixesToInclude("Contoso")` only widens the reflection fallback (prefix `Cratis` by default); generated discovery ignores it. Configure it before discovery initializes.
- Artifacts discovery cannot reach: `ChronicleOptions.ExplicitArtifacts` (`RegisterEventType`, `RegisterReactor`, `RegisterReactor<T>(ReactorRegistrationOptions.FromEventStore("billing"))` for a reactor reading another store's inbox, `RegisterReducer`, `RegisterConstraint`, `RegisterEventSource`, `RegisterMigration`, `RegisterProjection<T>(define, id)`, `RegisterReadModel<T>()`, `RegisterReactor(id, define)`). Applies to event stores created afterwards and only while `AutoDiscoverAndRegister` is on. For an existing store use `eventStore.Projections.Register<T>(...)` / `eventStore.Reactors.Register(...)`.
- `[assembly: ArtifactsRequireOptIn]` on a shared library removes its model-bound commands/queries from every host except those calling `options.Artifacts.Include(typeof(SomeType).Assembly)` in `ArcOptions`.
- `[ExcludeFromDiscovery]` on a command, read model or query method hides it from catalogs and API descriptions only; the endpoint stays mapped.

## Dependency injection

- Arc calls `AddBindingsByConvention()` and `AddSelfBindings()`. Convention: interface `IInvoiceNumbers` binds to `InvoiceNumbers` only when both are in the same namespace and exactly one non-ignored implementation exists; an existing registration wins.
- Moving only the interface or only the class silently drops the binding; move them together or register explicitly (`services.AddSingleton<IInvoiceNumbers, InvoiceNumbers>()`).
- Lifetime is transient unless `[Singleton]` or `[Scoped]`; there is no transient marker. `[IgnoreConvention]` excludes a class from both conventions.

## Not supported in this SDK

- Not supported in this SDK: pinning the read-model identifier independently of its full type name — keep the type identity or explicitly rebuild/migrate the successor. `[ReadModelName]` only pins the container.
- Not supported in this SDK: automatic observer rename aliases — pin the old ID and scope for continuity; remove a genuinely abandoned observer only after cutover.
- Not supported in this SDK: a built-in comparison of MSBuild proxy route options and `GeneratedApis` — compare generated client URLs with the mapped endpoints.
