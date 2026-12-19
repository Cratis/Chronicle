<!-- cratis-ai-managed: skills/cratis-chronicle-connect-application/references/csharp.md -->
# Connect a .NET workload to Chronicle

## Contents

- Host setup (below)
- Select a partition and prove readiness
- Edge cases: readiness of another store, Arc host deployment
- Not supported in this SDK

Names are illustrative. For a standalone ASP.NET Core service reference `Cratis.Chronicle.AspNetCore`; for a generic host or owned client reference `Cratis.Chronicle`. Supply `Cratis:Chronicle:ConnectionString` from deployment secrets, including `skipTlsValidation=false` for a shared endpoint. Make the kernel reachable and its certificate trusted before diagnosing registration.

```csharp
using Cratis.Chronicle;

var builder = WebApplication.CreateBuilder(args);
builder.AddCratisChronicle(options =>
{
    options.EventStore = "dispatch";
    options.UseAutomaticMiddleware = false;
});
var app = builder.Build();
app.UseRouting();
// In an authenticated app, place authentication and authorization here.
app.UseCratisChronicle();
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });
await app.RunAsync();
```

`AddCratisChronicle` already registers the `chronicle` health check with the tags `chronicle` and `ready`; do not register it again. Map it only into readiness: a host that cannot reach the kernel stays alive but does not serve, and restarting it does not bring the kernel back. A `MapHealthChecks` without a predicate runs every check, so set one on both endpoints. To report `Degraded` instead of `Unhealthy`, call `builder.Services.AddChronicleHealthCheck(HealthStatus.Degraded)` before `AddCratisChronicle`; the first registration wins and a later call does nothing.

Use explicit placement when identity or tenant resolution depends on earlier middleware. Otherwise leave automatic middleware enabled and still call `UseCratisChronicle()` for host setup. Set `options.UnitOfWork.ReportFailuresBeforeResponseStarts = true` when request completion failures must affect the response. For an integrated Arc host use `cratis-arc-host-application` instead of registering Chronicle twice. For a generic worker use `Host.CreateApplicationBuilder(args)` and `builder.AddCratisChronicle(o => o.EventStore = "dispatch")`; there is no HTTP middleware.

## Select a partition and prove readiness

Inject the scoped `IEventStore` for work in the resolved namespace. Never retain it in a singleton. On `IChronicleClient`, `await client.GetEventStore("dispatch", authorizedNamespace)` selects explicitly; without a namespace the client first honors a matching observer delivery context, then its resolver. Plain hosts default to the default namespace; ASP.NET Core uses `x-cratis-tenant-id`. Do not trust a header or subdomain as authorization. Reject unauthorized or missing tenant context before using the store.

For a different trusted header use `options.WithHttpHeaderNamespaceResolver("X-Dispatch-Partition")`; for a validated host name use `options.WithSubdomainNamespaceResolver()`. Supply any other resolver as an instance through `configure: b => b.WithNamespaceResolver(resolver)`; an instance wins over the header default. Claim routing needs an instance that is handed the request principal, because the resolver cannot find it by itself in ASP.NET Core:

```csharp
var accessor = new HttpContextAccessor();
builder.Services.AddSingleton<IHttpContextAccessor>(accessor);
builder.AddCratisChronicle(
    options => options.EventStore = "dispatch",
    configure: b => b.WithNamespaceResolver(
        new ClaimsBasedNamespaceResolver(() => accessor.HttpContext?.User, "partition")));
```

Omit the claim name to read `tenant_id`. An unauthenticated principal or a missing or empty claim resolves to the default namespace, so require the claim in authorization before any store access. For an owned client pass the same instance as `new ChronicleClient(options, namespaceResolver: resolver)`. When Arc owns tenancy, per-tenant namespace selection belongs to `cratis-arc-isolate-tenant`.

For a wiring check **only in two disposable namespaces**, use the host client and a discovered fact:

```csharp
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Registrations;

var store = await client.GetEventStore("dispatch", "test-east");
var registered = await store.WaitForRegistration(TimeSpan.FromSeconds(30));
if (!registered.IsSuccess)
    throw new InvalidOperationException(
        $"Registration failed: {string.Join(", ", registered.Failures.Select(_ => _.ArtifactType.Name))}", registered.Failure);
var id = EventSourceId.New();
var write = await store.EventLog.Append(id, new ParcelAccepted("Dock A"));
if (!write.IsSuccess) throw new InvalidOperationException("Append failed");
var here = await store.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, id);
var other = await client.GetEventStore("dispatch", "test-west");
var elsewhere = await other.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, id);
if (here.Count != 1 || elsewhere.Count != 0) throw new InvalidOperationException("Unexpected partition contents");

[EventType("parcel-accepted")]
public record ParcelAccepted(string Dock);
```

`store.Registration` is the current snapshot. A wait expiring throws `TaskCanceledException`; a completed failure returns an outcome. `IsSuccess` can be false while `Failure` is null: `Failure` is an exception that ended the whole run, and `Failures` lists the individual artifacts that did not register (each with `ArtifactType` and its `Failure`), so report both before retrying. When reading `store.Registration` directly, check `IsRegistering` too; while it is true the other members describe the previous run. The outcome covers projections and model-bound read models only, not reactors or reducers: wait for those with `store.Reactors.WaitTillSubscribed<T>()` / `WaitTillActive<T>()` (`Cratis.Chronicle.Reactors`) or the `store.Reducers` equivalents (`Cratis.Chronicle.Reducers`). Never gate on `IConnectionLifecycle.IsConnected`. Neither connection nor successful registration proves an observer processed the write. The health check tests connectivity and registration without appending; with automatic registration off it can be healthy on connectivity alone. To prove an observer caught up, use `cratis-chronicle-inspect-observer`; for real appends, constraints and transactions use `cratis-chronicle-record-event`.

Discovered `ICanSeedEvents` implementations run as the last registration step, after observers are registered. Scope tenant-specific seed data with `builder.ForNamespace("test-east")` inside `Seed`; unscoped entries apply to every namespace. Seeding is not a readiness gate: a seeder that fails to activate or run is logged and registration still succeeds, so verify seeded history by reading it. `cratis-chronicle-record-event` owns writing seeders.

Use `await client.GetEventStores(ct)` and `await store.GetNamespaces(ct)` for routing diagnostics. `client.EvictEventStores()` detaches cached stores from automatic registration; reacquire handles. This is not `await store.RemoveNamespace(name, ct)`, which is destructive. For a tool use `using var client = new ChronicleClient(options);`; let the host dispose its own client after dependent work stops.

- [Transport and credentials](csharp-transport.md) — URI, authentication, trust, timeouts and session settings.
- [Registration and workload policy](csharp-workload.md) — discovery, delivery, transaction and operational defaults.
- [Client services](csharp-services.md) — injectable services, the event store's members, identity and causation, connection failures and federation management.
- [Behavior patterns](csharp-patterns.md) — ask what a user or scope usually does.

## Edge cases

- **Readiness of a store the health check does not cover.** The `chronicle` health check is the default and reports the configured store only. For another store the application opens itself, read `client.GetStartupStatus("orders", EventStoreNamespaceName.Default, RegistrationMode.Inline)` in your own readiness endpoint and answer ready only when `State` is `EventStoreStartupState.Completed`. The other states are `NotStarted`, `Connecting`, `Registering` and `Failed`; `PendingArtifacts` lists the kinds of registration work still outstanding and is empty outside registration. The call is local: it neither opens the store nor contacts the kernel, so open the store on the normal startup path. Pass exactly the store name, namespace and registration mode the store was opened with (`options.RegistrationMode` unless a mode was passed to `GetEventStore`); no namespace is resolved for you, and a combination the client has not opened answers `NotStarted`. `Completed` means registration finished on the current connection, not that an observer has caught up.
- **Arc host deployment.** Deploy a current Arc integration, Chronicle client and kernel together, and upgrade them together. Arc command features such as completing a stream scoped to one event source, several concurrency guards for one event source ID in the same command, and the generated-ID freshness check on staged events rely on all three; do not work around a mismatch in the command.

## Not supported in this SDK

- Borrowing a raw gRPC channel with caller-retained lifetime: let Chronicle construct its transport. Even the constructor accepting `IChronicleConnection` disposes that connection.
- A standalone `IEventStore` ensure-namespace operation: open the intended partition through `GetEventStore` with registration enabled; do not infer creation from listing.
- A client option for a global reactor error callback: surface processing failures through observer diagnostics. Custom reactor return values use side-effect handlers, not connection options.
