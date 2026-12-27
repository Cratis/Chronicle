<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/csharp.md -->
# Host an Arc application in C#

## Contents

- Choose one bootstrap
- Verify with a probe query
- Builder extensions
- Compose request services
- Serve a frontend
- Endpoint groups
- Invariant culture
- Trimmed and NativeAOT hosts
- Event-model viewer
- Declare availability
- Not supported in this SDK
- Common mistakes

## Choose one bootstrap

| Bootstrap | Package | Use when |
| --- | --- | --- |
| `AddCratisArc()` + `UseCratisArc()` on `WebApplicationBuilder` / `WebApplication` | `Cratis.Arc` | **Default** for an ASP.NET Core application without event sourcing. Registers no event store, database or authentication scheme. |
| `AddCratis()` + `UseCratis()` | `Cratis` | The application uses Chronicle. Registers Arc, the Chronicle client and the Microsoft Identity Platform header scheme together. Connect the kernel with the `cratis-chronicle-connect-application` skill. |
| `ArcApplication.CreateBuilder(args)` + `AddCratisArc()` + `UseCratisArc()` | `Cratis.Arc.Core` | A console service or worker that needs commands and queries over HTTP without ASP.NET Core. Do not reference `Cratis.Arc` in this host: its controller discovery needs MVC services the self-hosted listener does not register. |

For a new web project use `Microsoft.NET.Sdk.Web`, target the latest .NET, enable implicit usings and run `dotnet add package Cratis.Arc`. The default finite-query host is:

```csharp
using Microsoft.AspNetCore.Builder;

var builder = WebApplication.CreateBuilder(args);
builder.AddCratisArc();

var app = builder.Build();
app.UseCratisArc();
app.Run();
```

Combined host. `EventStore` names the Chronicle event store; the tenant selects its namespace:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddCratis(configureChronicleOptions: options => options.EventStore = "Dispatch");

var app = builder.Build();
app.UseCratis();
app.Run();
```

`AddCratis` takes `configureArcOptions`, `configureArcBuilder`, `configureChronicleOptions` and `configureChronicleBuilder`. It authenticates nobody until `TrustForwardedIdentityHeaders` is enabled or another scheme is registered; see [authentication and identity](csharp-identity.md).

### Add Chronicle to an existing Arc host

Default: reference the `Cratis` package in the ASP.NET Core host and replace `AddCratisArc()` / `UseCratisArc()` with `AddCratis()` / `UseCratis()`, moving the existing callbacks to `configureArcOptions` and `configureArcBuilder`.

- **Exception, the host brings its own authentication:** keep the `Cratis` package reference and split the registration, which leaves out the Microsoft Identity Platform header scheme. `UseCratis()` calls both activations, so a split host calls both itself:

  ```csharp
  builder.AddCratisArc(configureBuilder: arc =>
      Microsoft.AspNetCore.Builder.ArcBuilderExtensions.WithChronicle(arc));

  var app = builder.Build();
  app.UseCratisArc();
  app.UseCratisChronicle();
  ```

  The explicit static call selects the ASP.NET Core `WithChronicle`; the generic-host one has the same name.
- **Avoid** referencing only `Cratis.Arc.Chronicle` in an ASP.NET Core host: it supplies the generic-host integration, not the ASP.NET Core extensions above. Avoid registering the Chronicle client beside `AddCratisArc()` without `WithChronicle`: Arc then does not know about Chronicle, and `ARCCHR0005` reports it when the project uses Chronicle types.
- **Registration starts no kernel.** Run a compatible Chronicle kernel and configure connection, event store and namespace (`cratis-chronicle-connect-application`). The existing read-model storage registration (`Cratis.Arc.MongoDB` or Entity Framework Core) stays, and sharing a host does not align it with Chronicle's sink: database, collection or table naming, key mapping and serialization must match for an existing query to read what a projection writes.
- **Existing rows are not history.** Adding a projection does not turn stored rows into events: decide how they become events (import initial facts, backfill, or cut over to a new model) and stop the old direct writes before the projection runs. Moving a decision onto events is `cratis-chronicle-protect-decision`.

For trusted in-process commands and queries without a listener, reference `Cratis.Arc.Core` and use `Host.CreateDefaultBuilder(args).AddCratisArcCore().Build()` (`using Cratis.Arc;`). Do not pass `configureBuilder` on that overload: it throws. Register dependencies through the generic host instead.

See [host configuration](csharp-configuration.md) for route contracts, validation, tenancy, observables and operational settings. For a capability port, read [verified callers](csharp-callers.md).

Self-hosted listener:

```csharp
using Cratis.Arc;

var builder = ArcApplication.CreateBuilder(args);
builder.AddCratisArc(options => options.Hosting.ApplicationUrl = "http://localhost:5000/");

var app = builder.Build();
app.UseCratisArc();
await app.RunAsync();
```

`Hosting.ApplicationUrl` applies to this host only and defaults to `http://+:5001/`, which binds every interface; set a loopback URL locally. `ArcApplicationBuilder` exposes `Services`, `Configuration`, `Environment`, `Logging` and `Metrics`; register hosted services with `builder.Services.AddHostedService<T>()`. ASP.NET Core hosts use their own listener settings.

`AddCratisArc(configureOptions, configureBuilder, configSectionPath)` binds the `Cratis:Arc` section, then runs `configureOptions`, so code wins over configuration. `configureBuilder` receives the `IArcBuilder` used for the add-ons below.

## Verify with a probe query

A read model with a public static query needs no store. The names are illustrative:

```csharp
using Cratis.Arc.Queries.ModelBound;

namespace Dispatch.Diagnostics;

[ReadModel]
public record ServiceStatus(string State)
{
    public static ServiceStatus Current() => new("Ready");
}
```

Run the host and request `GET /api/dispatch/diagnostics/current` at the printed address. Expect HTTP 200, `isSuccess: true` and `data.state` equal to `Ready`. Routes are the prefix, the namespace segments and the operation name, lower-cased and kebab-cased; `GET /.cratis/queries` lists what was discovered. For an observable query, append `?waitForFirstResult=true&waitForFirstResultTimeout=5` for one result within five seconds (default timeout: 30 seconds). To subscribe instead, enable `app.UseWebSockets()` before `UseCratisArc()` on ASP.NET Core and allow upgrades through the proxy.

## Builder extensions

Call these on the `IArcBuilder` passed to `configureBuilder` (`configureArcBuilder` with `AddCratis`).

| Extension | Package | Adds |
| --- | --- | --- |
| `WithMongoDB(...)` | `Cratis.Arc.MongoDB` | MongoDB collections; see `cratis-arc-connect-storage`. |
| `WithEntityFrameworkCore(...)` | `Cratis.Arc.EntityFrameworkCore` | Relational contexts; see `cratis-arc-connect-storage`. |
| `WithNeo4j(...)` | `Cratis.Arc.Neo4j` | Graph read sessions; see `cratis-arc-connect-storage`. |
| `WithChronicle(...)` | `Cratis` (ASP.NET Core) or `Cratis.Arc.Chronicle` (generic host) | Chronicle on an explicitly composed host. Same method name, different options type; import only one namespace. |
| `arc.WithNeo4jGraphViews()` | `Cratis.Arc.Neo4j.Chronicle` | Typed Chronicle graph reads over the configured Neo4j session. |
| `WithAvailability(...)` | `Cratis.Arc.Availability` | Availability gates; see below. |
| `WithCapabilities(...)`, `WithVerifiedCallers(...)`, `WithPersonalAccessTokens(...)`, `WithMcp(...)` | `Cratis.Arc`, `Cratis.Arc.PersonalAccessTokens`, `Cratis.Arc.Mcp` | A verified-caller port for agents; see `cratis-arc-expose-mcp-operation`. |
| `WithoutControllers()` | `Cratis.Arc` | Turns MVC controller endpoints off at run time. |

## Compose request services

`AddCratisArc` (and `AddCratis`) and `ArcApplication.CreateBuilder` turn on `ValidateScopes` only when the environment name matches `Development` (case-insensitively), and keep `ValidateOnBuild` off. Under any other name (`Staging`, `Production`, `Local`), a singleton that takes a scoped service (tenant storage, the event log) in its constructor is not rejected and keeps the first instance forever. With `ValidateScopes = true`, Microsoft DI rejects that singleton when it is resolved. It does not detect a reference you capture by hand from a child scope. To turn the check on in every environment, set `ValidateScopes = true` and keep `ValidateOnBuild = false`; turning `ValidateOnBuild` on fails `Build()`. Where you set it depends on the host:

- `WebApplicationBuilder`: call `builder.Host.UseDefaultServiceProvider(o => { o.ValidateScopes = true; o.ValidateOnBuild = false; })` after `AddCratisArc` or `AddCratis`. The last call wins, so a call before them is discarded.
- `IHostBuilder` with `AddCratisArc`: call `UseDefaultServiceProvider` with the same options on the host builder itself, after `AddCratisArc`.
- `ArcApplication.CreateBuilder`: call `ConfigureContainer` with a `DefaultServiceProviderFactory` carrying those options. It replaces Arc's defaults whether it comes before or after `AddCratisArc`.
- `AddCratisArcCore()` on the generic host: Arc does not change the provider options, so the host's own settings apply.

Register dependencies on the host (`builder.Services.AddScoped<IDepotDirectory, DepotDirectory>()`), not in a static handler. Use an Arc policy for shared authorization across host types:

```csharp
using Cratis.Arc.Authorization;

// During registration:
builder.Services.AddArcAuthorizationPolicy<ReleaseLoads>("release-loads");

public class ReleaseLoads : IAuthorizationPolicy
{
    public ValueTask<bool> IsAuthorized(AuthorizationPolicyContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(context.Principal.HasClaim("permission", "load:release"));
}
```

Apply the named requirement to the operation as in `cratis-arc-authorize-request`. For cross-cutting checks instead, Arc discovers implementations of `ICommandFilter.OnExecution(CommandContext)` and `IQueryFilter.OnPerform(QueryContext)` returning `Task<CommandResult>` and `Task<QueryResult>` respectively. Do not use a filter as the authority for the caller's identity.

For a resource borrowed for command execution, implement `ICommandExecutionScope.Begin(context)` and `Complete(context, result)`. Arc discovers the scope and completes scopes in reverse order, even on failure; tolerate completion without a successful begin. Validation-only requests do not run this lifecycle. Implement `IAsyncCommandExecutionScope.BeginAsync` for awaited setup after synchronous begins. To participate in a deferred operation commit, implement `ICommandOperationExecutionScope` with `IsCommitParticipant` and `GetCommitDisposition(context)`; at most one participant may commit, and command success alone is not evidence that it did.

## Serve a frontend

An ASP.NET Core host uses ASP.NET Core's own static-file and fallback middleware. The self-hosted listener has its own:

```csharp
app.UseStaticFiles();                 // serves GET requests from wwwroot
app.MapFallbackToFile();              // unmatched GET requests get index.html
app.UseCratisArc();
```

`UseStaticFiles(options => ...)` accepts `FileSystemPath` (default `wwwroot`), `RequestPath` (URL prefix, default root), `ServeDefaultFiles`, `DefaultFileNames` and `ContentTypeMappings`. Default documents are tried in order: index.html, index.htm, default.html, default.htm. For example, `app.UseStaticFiles(o => { o.FileSystemPath = "public"; o.RequestPath = "/ui"; o.DefaultFileNames = ["home.html"]; o.ContentTypeMappings[".geojson"] = "application/geo+json"; });` mounts that directory at `/ui`. The fallback path is relative to the first static-file root. Static files bypass command and query authorization, so put only public assets in a served directory.

To ship the host and its frontend as one deployable (build order, environment variables, the ingress in front), read [deployment](csharp-deployment.md).

For Swagger or OpenAPI, extra endpoints on the self-hosted listener and mapping an exception to a status and error code, read [custom endpoints, API description and exception responses](csharp-http.md).

## Endpoint groups

`[EndpointGroup("internal")]` on a command, a read model, one query method or the assembly places those operations in a named group. A method's attribute wins over its type, which wins over its assembly. Assign the group a port, and make the host listen on it:

```csharp
builder.WebHost.UseUrls("http://*:5000", "http://*:5001");
builder.AddCratisArc(options => options.EndpointGroups.Assign("internal", 5001).SetRoutePrefix("internal", "ops"));
```

For diagnostics, `HasGroups` detects assigned ports, `PortsFor(group)` lists them, `IsGroupPort(port)` tests a port, `ScopeFor(port)` describes its groups and `RoutePrefixFor(group, defaultPrefix)` returns its effective prefix.

A group decides where an endpoint is reachable, not who may call it: keep authorization on the operations and keep the group port off the public network. `EndpointGroups:ServeDefaultGroupOnGroupPorts` also serves ungrouped operations on group ports.

## Invariant culture

Call `builder.UseInvariantCulture()` on a `WebApplicationBuilder` or `IHostBuilder` (or `app.UseInvariantCulture()` on a `WebApplication`) when number and date parsing must not depend on the machine's regional settings. For `ArcApplication`, set `CultureInfo.DefaultThreadCurrentCulture` and `DefaultThreadCurrentUICulture` to `CultureInfo.InvariantCulture` before building.

## Trimmed and NativeAOT hosts

- `builder.AddCratisArc(configureBuilder: arc => arc.WithoutControllers())` disables MVC endpoints at run time; set the MSBuild property `CratisArcControllersSupport=false` to remove controller support from a trimmed or AOT publication.
- Register the application's source-generated JSON context with `options.AddJsonTypeInfoResolver(AppJsonContext.Default)`. It is placed ahead of Arc's own resolver. Include the closed `CommandResult<TResponse>` types for typed command responses in that context.
- Verify on the published artifact: execute a typed-response command and assert the response deserializes with its data.

## Event-model viewer

`Cratis.Arc.Screenplay.Embedded` serves a read-only board of the application's commands, events and read models at `/.cratis/event-model/`, built from documents embedded at build time. With the `Cratis` package, `UseCratis()` maps it automatically for a Debug build running in Development. Otherwise map it explicitly, and only where intended:

```csharp
if (app.Environment.IsDevelopment())
{
    app.MapCratisEventModel();
}
```

`MapCratisEventModel(assemblies)` returns a route group, so `.RequireAuthorization()` puts the whole viewer behind the host's policy. Opt out of automatic mapping with `builder.Services.AddCratisEventModelViewer(options => options.Enabled = false)`.

Whether the build contains the documents and whether the host serves them are two separate decisions; a viewer outside Development needs both.

- **Documents.** A direct reference to `Cratis.Arc.Screenplay.Embedded` generates them in every configuration. The `Cratis` package leaves them out of a Release build: set `<CratisEmbeddedScreenplayEnabled>true</CratisEmbeddedScreenplayEnabled>` in the application project to ship them. Setting it to `false` keeps them out; removing the mapping does not remove documents already embedded.
- **Serving.** Automatic mapping covers only a Debug build running in Development. Default for a shared environment such as staging: ship the Release build with the documents enabled, and map the viewer explicitly for that environment behind a policy, `app.MapCratisEventModel().RequireAuthorization("Developers")`. The host must have authentication and that policy registered; the group covers the viewer, its assets and every document query.
- **Exception, keep `UseCratis()` mapping it:** `AddCratisEventModelViewer(options => { options.Enabled = true; options.RequireAuthorization = true; options.AuthorizationPolicy = "Developers"; })`. `Enabled = true` alone serves the viewer in any build and environment, adds no authorization and generates no documents.
- **Avoid** running a promoted image as Development or shipping a Debug build to get the viewer. It reveals commands, events, read models and feature boundaries, and is unauthenticated by default.

## Declare availability

When a part is offered only to some tenants, users or system callers (a package, staged rollout, preview or incident switch), register `arc.WithAvailability()`. Read [availability](csharp-availability.md) for audience and suspension sources, typed gate declarations, asking whether one part is available for given input (`IUnavailableParts.Get(PartQuestion)`), and building or evaluating the availability manifest file. Availability is not authorization; `cratis-screenplay-availability` teaches the declaration language.

## Not supported in this SDK

- No Arc settings for an OpenAPI dialect or explorer label formatting: configure the API description tooling separately; do not change generated routes for display.
- No Arc identity-cookie secure-policy switch: configure the host authentication cookie and trusted HTTPS termination instead.
- No Arc worker-pool, overload retry, HTTP size/deadline, or command compensation deadline options. Use ASP.NET Core listener limits, rate limiting and application-owned resource deadlines. `Hosting.ApplicationUrl` is an address, not a capacity limit.
- No Arc configuration for maximum live connections, subscriptions per connection, frame/byte budgets or connection lifetime. Bound these at the server or gateway, retaining Arc’s per-subscription emission bound. Use application telemetry for diagnostics beyond query health.
- No feature-directory scan or explicit-only operation list: include the assembly containing the artifacts. No self-hosted well-known-files allowlist or implemented directory listing (`EnableDirectoryBrowsing` is declared but not consumed); publish selected public files explicitly.

## Common mistakes

- Do not omit either half of the registration and activation pair, and do not mix `AddCratis` with a second `AddCratisArc`.
- Do not add a controller for a model-bound query; put the method on its read model.
- Do not register MongoDB through both `WithMongoDB()` and `UseCratisMongoDB()` / `AddCratisMongoDB()`.
- Do not expose a group port, the event-model viewer or discovery endpoints publicly by accident; review their effective mappings and access policy.
