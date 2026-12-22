<!-- cratis-ai-managed: skills/cratis-platform-configure-environment/references/csharp.md -->
# Bind a .NET host to its Chronicle environment

## Contents

- Prerequisites
- Configuration keys
- Register the client
- Supply the binding from Aspire
- Event store name
- Namespace resolution
- Refuse to start on a missing binding
- Prove the binding
- Diagnostics
- Log a connection string safely
- Not supported in this SDK
- Gotchas

Names such as `warehouse`, `contoso`, `fixture-probe`, `FixtureSeeded` and `Warehouse:Namespace` are illustrative.

## Prerequisites

- An ASP.NET Core host (`WebApplicationBuilder`) needs the `Cratis.Chronicle.AspNetCore` package. A worker or console host (`IHostApplicationBuilder`) needs `Cratis.Chronicle`. An Aspire AppHost needs `Cratis.Chronicle.Aspire`.
- The registration methods live in `Microsoft.AspNetCore.Builder` and `Microsoft.Extensions.Hosting`, so the default host usings find them. Most types below are in `Cratis.Chronicle`. The exceptions are `Cratis.Chronicle.Events` (event types, `GetEventType()`) and `Cratis.Chronicle.Connections` (`ChronicleConnectionString`).

## Configuration keys

The client binds the `Cratis:Chronicle` section of host configuration. In environment variables, `:` becomes `__`, so `Cratis:Chronicle:ConnectionString` is set as `Cratis__Chronicle__ConnectionString`.

| Key | Selects | When unset |
| --- | --- | --- |
| `Cratis:Chronicle:ConnectionString` | The kernel | Falls back to `ConnectionStrings:chronicle` |
| `ConnectionStrings:chronicle` | The kernel, through a connection that an orchestrator injected | Falls back to `ChronicleConnectionString.Development` |
| `Cratis:Chronicle:EventStore` | The event store | A derived name (see Event store name) |
| `Cratis:Chronicle:ProgramIdentifier` | The program's identity, which is also the first source of a derived store name | A derived store name uses the entry assembly name |
| `Cratis:Chronicle:NamespaceHttpHeader` | The header that the header resolver reads (ASP.NET Core only) | `x-cratis-tenant-id` |

The namespace has no configuration key. It comes from a resolver that you choose in code (see Namespace resolution).

The connection string comes from the first of these sources that has a value:

1. A `ConnectionString` assigned in the `configureOptions` callback. This includes an explicit assignment of `ChronicleConnectionString.Development`.
2. `Cratis:Chronicle:ConnectionString`, or `<configSection>:ConnectionString` when you passed `configSection`.
3. `ConnectionStrings:chronicle`, or `ConnectionStrings:<name>` with `AddCratisChronicleUsingConnectionString`. An empty or whitespace value counts as absent.
4. `ChronicleConnectionString.Development`: `localhost:35000` with the kernel's development client credentials.

Inside a single key, the host's configuration providers decide the value. With the default host, the command line overrides environment variables, which override `appsettings.{Environment}.json` and then `appsettings.json`.

## Register the client

This is the default path for an ASP.NET Core host with a single tenant. The resolver line matters because the ASP.NET Core client otherwise takes the namespace from a request header (see Namespace resolution).

```csharp
using Cratis.Chronicle;

var builder = WebApplication.CreateBuilder(args);

builder.AddCratisChronicle(options =>
    options.EventStoreNamespaceResolverType = typeof(DefaultEventStoreNamespaceResolver));

var app = builder.Build();
app.UseCratisChronicle();
app.Run();
```

Inject the binding through the deployment's configuration provider. If launching from Bash, load `CHRONICLE_CONNECTION_STRING` from the secret provider first, then export both settings so the new host inherits them:

```bash
export Cratis__Chronicle__ConnectionString="${CHRONICLE_CONNECTION_STRING:?Load the Chronicle connection string from the secret provider}"
export Cratis__Chronicle__EventStore="warehouse"
```

At start-up the log should show `Chronicle client using event store 'warehouse'.` Any other name means the event store key never reached the host. Look for a typo in the key, a different `configSection`, or an `EventStore` assignment in code.

A worker host registers the client the same way. Its default resolver is already the fixed `Default` namespace:

```csharp
var builder = Host.CreateApplicationBuilder(args);
builder.AddCratisChronicle();
builder.Build().Run();
```

Registration API:

- `AddCratisChronicle(configureOptions?, configSection?, configure?)` registers the client on a `WebApplicationBuilder` or `IHostApplicationBuilder`.
  - `configureOptions` sets options in code: `ChronicleAspNetCoreOptions` on a web host, `ChronicleClientOptions` on a worker. It runs after configuration binding, so whatever it assigns wins.
  - `configSection` replaces the `Cratis:Chronicle` section path, for example `"Services:Chronicle"`.
  - `configure` receives the `IChronicleBuilder`. Use it to set a namespace resolver instance.
- `AddCratisChronicleUsingConnectionString(connectionStringName, configureOptions?, configSection?, configure?)` is the same, but the named fallback reads `ConnectionStrings:<connectionStringName>`. A blank name throws.
- `AddCratisChronicle` registers a hosted service that starts the connection in the background after the host starts. `app.UseCratisChronicle()` marks the call for diagnostics and places Chronicle middleware when automatic placement is disabled. For manual placement call it after routing, authentication and authorization. Omitting it logs a warning; it does not turn off connection startup.

## Supply the binding from Aspire

In the AppHost, add the kernel and reference it from the application project:

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var chronicle = builder.AddCratisChronicle();
builder.AddProject<Projects.WarehouseApi>("warehouse-api")
    .WithReference(chronicle);

builder.Build().Run();
```

The resource is named `chronicle` unless you pass a name. The reference injects `ConnectionStrings__chronicle` with the value `chronicle://<host>:<port>` into the project. The client uses it when no code assignment or `Cratis:Chronicle:ConnectionString` hides it. The injected value carries no credentials, so the client signs in with the development credentials. Use it for local work only.

- **The resource has another name:** with `builder.AddCratisChronicle("events")` in the AppHost, register the application with `builder.AddCratisChronicleUsingConnectionString("events")`.
- **The application still reaches another server:** look for an inherited `Cratis__Chronicle__ConnectionString` (from the shell, a launch profile or the IDE) or a `ConnectionString` assignment in `configureOptions`. Both win over the injected connection. Remove the override and repeat the fixture read.

## Event store name

- Set `Cratis:Chronicle:EventStore` in every environment. You can also assign `options.EventStore = "warehouse"` in `configureOptions` when the name is the same in every environment.
- **Derived name.** When no name is set, the client derives one from `ProgramIdentifier` when that is set, and from the entry assembly name otherwise. The characters `/ \ . " $ * < > : | ? +`, spaces and control characters become `-`. Repeated `-` collapse, leading and trailing `-` are trimmed, and the result is cut to 32 bytes. `Warehouse.Api` becomes `Warehouse-Api`. Do not rely on a derived name: renaming an assembly silently moves the application to a new, empty store.
- **No name at all.** When no name is set and none can be derived, options validation stops the host at start-up. The validation message names `Cratis:Chronicle:EventStore`.

## Namespace resolution

`IEventStore` is a scoped service. The namespace is resolved the first time `IEventStore` is resolved in a DI scope, which is once per request in ASP.NET Core. It stays fixed for the rest of that scope. The resolver itself is a singleton.

The resolver is picked in this order:

1. An instance set with `configure: chronicle => chronicle.WithNamespaceResolver(resolver)`.
2. `options.EventStoreNamespaceResolverType`. DI creates that type, so the constructor can take registered singletons.
3. The host default: the HTTP header resolver on ASP.NET Core, the fixed `Default` resolver on a worker.

| Strategy | How to select it | When the signal is missing |
| --- | --- | --- |
| Fixed `Default` | Worker default. On ASP.NET Core: `options.EventStoreNamespaceResolverType = typeof(DefaultEventStoreNamespaceResolver)` | Not applicable |
| Fixed, other name | A custom resolver that returns the configured name | Your choice; fail rather than fall back |
| HTTP header | **ASP.NET Core default.** `options.WithHttpHeaderNamespaceResolver("x-tenant")` to rename the header, or set `NamespaceHttpHeader` | `Default` (no header, empty value or no HTTP context) |
| Subdomain | `options.WithSubdomainNamespaceResolver()` (ASP.NET Core) | `Default` (a host with two or fewer labels, or no HTTP context) |
| Authenticated claim | `ClaimsBasedNamespaceResolver` with a principal accessor | `Default` (anonymous user, or a missing or empty claim) |
| Custom | A type that implements `IEventStoreNamespaceResolver` | Whatever `Resolve()` returns |
| Explicit per call | `IChronicleClient.GetEventStore(name, @namespace)` | Not applicable |
| Arc tenancy | Arc's `WithChronicle` sets `TenantNamespaceResolver` | Arc rejects a missing tenant when tenancy is required; an unresolved tenant maps to `Default` otherwise |

HTTP header behavior:

- A header with several distinct comma-separated values throws `AmbiguousNamespaceHttpHeader`, and the request fails. The same applies when the header is repeated with different values. A repeated identical value is accepted.
- At start-up the host logs a warning that any caller can set the header. Use the header resolver only behind a proxy that sets the header and strips the caller's copy. Validate allowed hosts before using the subdomain resolver; accept forwarded host information only from trusted proxies.
- On tenant-only paths, enforce membership and reject missing tenant context before resolving `IEventStore`. Do not let a missing signal select shared data. See `cratis-arc-isolate-tenant` for Arc's required tenancy and authorization.

**Authenticated claim.** Pass a principal accessor to the constructor:

```csharp
using Cratis.Chronicle;

public class TenantClaimNamespaceResolver(IHttpContextAccessor httpContextAccessor)
    : ClaimsBasedNamespaceResolver(() => httpContextAccessor.HttpContext?.User);
```

```csharp
builder.AddCratisChronicle(options =>
{
    options.EventStoreNamespaceResolverType = typeof(TenantClaimNamespaceResolver);
    options.UseAutomaticMiddleware = false;
});
```

- The ASP.NET Core client registers `IHttpContextAccessor`.
- The claim type is `tenant_id`. Pass another claim type as the second constructor argument when the identity provider uses a different claim.
- The constructor that takes only a claim type reads `ClaimsPrincipal.Current`. ASP.NET Core never sets that, so every request would resolve to `Default`.
- `UseAutomaticMiddleware = false` stops Chronicle's unit-of-work and causation middleware from being installed at the start of the pipeline. `app.UseCratisChronicle()` then places them where you call it, after authentication.
- Do not resolve `IEventStore` before authentication has run in the request.

**Custom resolver for a fixed, non-default namespace.** `Warehouse:Namespace` is the application's own key, not a Chronicle key:

```csharp
using Cratis.Chronicle;

public class ConfiguredNamespaceResolver(IConfiguration configuration) : IEventStoreNamespaceResolver
{
    readonly EventStoreNamespaceName _namespace = configuration["Warehouse:Namespace"] is { Length: > 0 } name
        ? name
        : throw new InvalidOperationException("Missing Warehouse:Namespace");

    public EventStoreNamespaceName Resolve() => _namespace;
}
```

Register it by type with `options.EventStoreNamespaceResolverType = typeof(ConfiguredNamespaceResolver)`. To pass an instance you built yourself, use `configure: chronicle => chronicle.WithNamespaceResolver(resolver)`. A resolver is shared across concurrent requests, so read per-request state through an accessor and never store it in a field. Compare a resolved namespace with `EventStoreNamespaceName.Default` to detect a request that fell through to the shared partition.

**Explicit namespace.** Background jobs, start-up tasks and admin tools have no request to resolve from, so they name the namespace:

```csharp
var eventStore = await chronicleClient.GetEventStore("warehouse", "contoso");
```

`IChronicleClient` is a singleton in DI. An injected `IEventStore` blocks a thread while the store first opens; in request code inject the scoped `IEventStoreAccessor` and `await accessor.GetEventStore(cancellationToken)` instead. While a reactor or reducer handles an event, an `IEventStore` injected into it belongs to the namespace of the delivered event, not to the resolver's namespace. An explicit namespace passed to `GetEventStore` still wins.

**Arc tenancy.** Arc's `WithChronicle` registers the Chronicle client and sets `TenantNamespaceResolver`:

- In production, Arc's default tenant maps to `Default` and a named tenant maps to its own namespace. A rehearsal adds `~<lowercase rehearsal>` to an unqualified namespace (for example, `contoso~staging`).
- A tenant ID that contains a comma throws `TenantIdIsNotAValidNamespace`.
- If you set `EventStoreNamespaceResolverType` in Arc's options callback, or set a resolver in its builder callback, you replace Arc's mapping. See `cratis-arc-isolate-tenant`.

## Refuse to start on a missing binding

Run this check before `AddCratisChronicle`. Options validation accepts the development fallback, and the fallback warning only logs, so only an explicit check stops the host.

```csharp
using Cratis.Chronicle.Connections;

if (!builder.Environment.IsDevelopment())
{
    var connection = builder.Configuration["Cratis:Chronicle:ConnectionString"];
    if (string.IsNullOrWhiteSpace(connection))
        connection = builder.Configuration.GetConnectionString("chronicle");

    if (string.IsNullOrWhiteSpace(connection))
        throw new InvalidOperationException("Missing Chronicle connection string");
    if (string.IsNullOrWhiteSpace(builder.Configuration["Cratis:Chronicle:EventStore"]))
        throw new InvalidOperationException("Missing Chronicle event store name");

    RequireSingleServer(connection, allowedHost, allowedPort);
}

static void RequireSingleServer(string value, string allowedHost, int allowedPort)
{
    ChronicleConnectionString parsed;
    try
    {
        parsed = new ChronicleConnectionString(value);
    }
    catch
    {
        throw new InvalidOperationException("Invalid Chronicle connection string");
    }

    if (parsed.IsSrv || parsed.ServerAddresses.Count != 1)
        throw new InvalidOperationException("Chronicle connection string must name exactly one server");

    if (!string.Equals(parsed.ServerAddress.Host, allowedHost, StringComparison.OrdinalIgnoreCase) ||
        parsed.ServerAddress.Port != allowedPort)
        throw new InvalidOperationException("Chronicle connection string does not name the allowed server");
}
```

- **Expected outcome.** A missing, unparsable, SRV, multi-server or mismatched value stops start-up with one of the fixed messages, and no connection is attempted. The allowed host and port continue.
- **Never put the value or the parser's exception in the message.** Both can carry credentials.
- **Several servers are allowed.** Drop `RequireSingleServer` and rely on the fixture read.
- **The binding comes from somewhere else.** Adjust the keys when you pass `configSection` or `connectionStringName`. Check that source instead when code assigns the connection string.
- **What the parser exposes:** `ServerAddress` (the first host and port, default port `35000`), `ServerAddresses` (every listed `host:port`) and `IsSrv` (a `chronicle+srv://` value, resolved through DNS).

## Prove the binding

Resolve the event store with the intended caller's context, then require the store name, the namespace and the fixture event:

```csharp
using Cratis.Chronicle;
using Cratis.Chronicle.Events;

[EventType]
public record FixtureSeeded(string Marker);

public static class BindingProbe
{
    public static async Task<bool> IsBound(
        IEventStore eventStore,
        EventStoreName expectedStore,
        EventStoreNamespaceName expectedNamespace)
    {
        if (eventStore.Name != expectedStore || eventStore.Namespace != expectedNamespace)
            return false;

        var fixture = await eventStore.EventLog.GetForEventSourceIdAndEventTypes(
            "fixture-probe",
            [typeof(FixtureSeeded).GetEventType()]);
        return fixture.Count > 0;
    }
}
```

- **Use the event type that this environment's seed appended for `fixture-probe`.** `FixtureSeeded` stands for that type. `EventLog.HasEventsFor("fixture-probe")` is a cheaper presence check, but it accepts any event.
- **A per-request resolver (header, subdomain, claim or Arc).** Use an operator-only endpoint and resolve `IEventStore` under its authenticated, authorized tenant context. Call the endpoint with each tenant's real selection signal. Rejection or shared fallback is not a tenant pass.
- **A fixed or explicit namespace.** Pass the store handle opened with the same configured binding and namespace selection as the actual workload, not one built from the expected values.
- **Report the outcome.** Report the three results and the expected names. Never report the connection string.

With `AutoDiscoverAndRegister` enabled, the default `RegistrationMode.Inline` can provision the store and namespace and registers discovered artifacts. `RegistrationMode.EventTypesOnly` ensures the store and registers only event types. `RegistrationMode.AtDeployment` does no automatic kernel provisioning or registration. For a host where deployment owns provisioning, set `options.RegistrationMode = RegistrationMode.AtDeployment` before startup; the hosted service itself opens a handle. Turning `AutoDiscoverAndRegister` off also suppresses automatic discovery and registration. None of these settings prevents explicit provisioning operations.

For read-only inspection, list the stores without opening a handle. The explicit mode on `GetEventStore` applies to that handle only and can be used to list namespaces without provisioning:

```csharp
var stores = await chronicleClient.GetEventStores();
if (!stores.Any(name => name.Value == "warehouse"))
    throw new InvalidOperationException("The expected Chronicle event store is missing.");

var inspection = await chronicleClient.GetEventStore("warehouse", EventStoreNamespaceName.Default, RegistrationMode.AtDeployment);
var namespaces = await inspection.GetNamespaces();
```

An unexpected store or namespace in these lists, such as `Warehouse` next to `warehouse` or `contso` next to `contoso`, points to a misspelt binding somewhere.

## Diagnostics

| Log message | When | Level |
| --- | --- | --- |
| `Chronicle client using event store '<name>'.` | Every start-up | Information |
| `Chronicle is using the built-in development connection while the host environment is '<environment>'. …` | The effective connection is exactly `ChronicleConnectionString.Development` and the environment is not `Development`. Start-up continues | Warning |
| `The Chronicle event store namespace is taken from the '<header>' HTTP header, which any caller can set. …` | The header resolver is active (ASP.NET Core) | Warning |

**Health check (ASP.NET Core only).** `AddCratisChronicle` registers a check named `chronicle` with the tags `chronicle` and `ready`.

- It opens the configured store and checks that the client is connected and, if automatic registration is on, that registration ran. With it off, a connected client can be healthy without registering anything. A completed no-op in `AtDeployment` mode does not attest that deployment provisioned the target.
- It never checks the namespace or any data. Do not use it to discover whether a target was already provisioned: opening the store can itself provision it in a provisioning mode. Use the inspection above and the app-side fixture probe.
- No endpoint exists until you map one:

```csharp
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });
```

To report another status while the kernel is unreachable, call `builder.Services.AddChronicleHealthCheck(HealthStatus.Degraded)` before `AddCratisChronicle`. The first registration wins.

## Log a connection string safely

- `connectionString.Redacted` renders a parsed `ChronicleConnectionString` with the user name, password, API key, certificate password and any credential-like option replaced by `REDACTED`.
- `ChronicleConnectionString.Redact(text)` does the same for raw configuration text. Input it cannot parse comes back as `REDACTED`.
- `ToString()` and string interpolation render every credential in clear text. Never log them.

## Not supported in this SDK

- **A configuration key for a fixed, non-`Default` namespace.** Use a custom resolver, or pass the namespace to `GetEventStore`.
- **Choosing the resolver from configuration.** `EventStoreNamespaceResolverType` is a type, so set it in `configureOptions`.
- **Claim type from configuration.** The `ClaimsBasedNamespaceResolverClaimType` option is not read. Pass the claim type to the `ClaimsBasedNamespaceResolver` constructor.
- **Header and subdomain resolvers outside ASP.NET Core.** They need an HTTP context. A worker uses a fixed namespace or `GetEventStore(name, @namespace)`.
- **Rejecting the development fallback through options validation.** Use the pre-registration check above.
- **A Chronicle health check on a worker host.** Run the fixture check from a scheduled job instead.

## Gotchas

- **ASP.NET Core resolves the namespace from a header unless you choose a resolver.** A web host that leaves the default lets any caller pick the namespace.
- **A connection string without credentials still authenticates.** The client signs in with the development credentials. The exception is `disableTls=true`: the kernel serves its token endpoint over TLS only, so a cleartext value without credentials sends none. To connect with no credentials at all, add `auth=none` (`chronicle://localhost:35000/?auth=none`). That works only against a kernel that has authentication turned off.
- **The development-fallback warning compares exact values.** An explicit `chronicle://localhost:35000` in production configuration is not warned about.
- **TLS certificate validation is skipped unless one setting asks for it.** Without `skipTlsValidation` in the connection string or `Cratis:Chronicle:Tls:SkipCertificateValidation`, the client skips server certificate validation. Put `skipTlsValidation=false` in every non-local connection string. `skipTlsValidation=true` is for a local development kernel's self-signed certificate. For the rest of the TLS setup, see `cratis-chronicle-connect-application`.
- **A `ConnectionString` assigned in `configureOptions` hides configuration in every environment.** This includes an assignment of the development value. Keep code assignments out of hosts that are deployed.
- **Resolve `IEventStore` per scope.** If you resolve it from the root provider or capture it in a singleton, it resolves once and keeps that first namespace for the life of the process.
