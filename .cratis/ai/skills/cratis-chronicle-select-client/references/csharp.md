<!-- cratis-ai-managed: skills/cratis-chronicle-select-client/references/csharp.md -->
# Select the .NET Chronicle dependency

## Application client (default)

In the service or worker `.csproj` that owns event-store operations, target the latest .NET. From its project directory:

```sh
dotnet add package Cratis.Chronicle
```

For a standalone process, keep one client for the process lifetime. This read-only probe lists stores visible to the configured client (names in the examples here are illustrative):

```csharp
using Cratis.Chronicle;

using var client = new ChronicleClient(args.Single());
foreach (var store in await client.GetEventStores())
    Console.WriteLine(store);
```

Supply the intended connection string from secure configuration in a deployed worker; the parameterless constructor selects the development connection. Restore and compile without adding a separate contracts dependency. An empty listing can be valid; even a successful listing doesn't test permission to write or observer delivery. Test the worker's actual operation in a disposable namespace before deployment. For connection failures use `cratis-chronicle-connect-application`.

The application package also delivers the Chronicle code analyzers; do not add `Cratis.Chronicle.CodeAnalysis` separately.

## Existing .NET host

For a Generic Host worker, the application package includes registration: call `builder.AddCratisChronicle()` on the `IHostApplicationBuilder` before building the host (`Microsoft.Extensions.Hosting`). Consume the registered client instead of constructing another.

For an ASP.NET Core service, install `dotnet add package Cratis.Chronicle.AspNetCore` in the web project. Register before building and call `UseCratisChronicle()` on the built application:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddCratisChronicle();
var app = builder.Build();
app.UseCratisChronicle();
app.Run();
```

By default the unit-of-work and causation middleware is installed automatically, so where `UseCratisChronicle()` sits in the pipeline does not change its position. Only when namespace resolution depends on the authenticated user, take over placement: register with `builder.AddCratisChronicle(options => options.UseAutomaticMiddleware = false);` and call `app.UseCratisChronicle()` after routing, authentication and authorization.

When Arc owns the ASP.NET Core host and the application is event-sourced, install `dotnet add package Cratis` instead of the packages above. It brings Arc, its Chronicle integration and `Cratis.Chronicle.AspNetCore`; register with `builder.AddCratis()` and activate with `app.UseCratis()` in place of the Chronicle calls. `AddCratis` also registers Microsoft Identity Platform authentication; to supply your own authentication, compose Arc and Chronicle separately as described in `cratis-arc-host-application`.

Both registrations use the `Cratis:Chronicle` configuration section and look for `ConnectionStrings:chronicle` as a fallback. To use a differently named fallback, replace the registration with `builder.AddCratisChronicleUsingConnectionString("dispatch")`; the argument is the configuration **name**, not the endpoint. Verify that a hosted operation reaches the intended store and namespace.

For Aspire orchestration only, install `Cratis.Chronicle.Aspire` in the AppHost and call `var kernel = builder.AddCratisChronicle();` on its distributed application builder (`Aspire.Hosting`). This declares the `chronicle` resource; reference it from the consuming project resource with `.WithReference(kernel)`. Look for the resource in Aspire; its presence does not install an SDK in the worker.

## Specification project

`Cratis.Chronicle.Testing` goes in the specification project only, never in the service; see `cratis-specifications-exercise-backend`.

## Wire inspection only

For a protocol tool that does not execute application operations, install `dotnet add package Cratis.Chronicle.Contracts`. Check encoding and decoding locally rather than opening a client:

```csharp
using Cratis.Chronicle.Contracts.Clients;
using ProtoBuf;

using var buffer = new MemoryStream();
Serializer.Serialize(buffer, new CompatibilityRequest { ClientType = ".NET" });
buffer.Position = 0;
Console.WriteLine(Serializer.Deserialize<CompatibilityRequest>(buffer).ClientType);
```

Expect `.NET`. This verifies the field survives serialization, not that a kernel accepts the message or that an observer is running.

## Not supported in this SDK

- Application operations from **contracts alone** — use the application client in the owning service. If a .NET caller only asks that service to perform work, install neither package there; for example, send an HTTP request to the service's dispatch endpoint and check its application result rather than appending the event a second time.
