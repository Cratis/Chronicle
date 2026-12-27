<!-- cratis-ai-managed: skills/cratis-chronicle-web-workbench/references/csharp.md -->
# Host the Workbench from an ASP.NET Core application

Use the kernel's own Workbench by default; no application package is needed to open it. Use an application listener only if operators need to reach the store through this deployment. It serves an embedded browser UI and API on a **separate port**, using the hosting application's Chronicle connection. It does not inherit authentication middleware from the application's request pipeline.

## Start a local listener

In an ASP.NET Core web project, reference `Cratis.Chronicle.Workbench`. The listener uses the `IServices` that `AddCratisChronicleConnection` (`Cratis.Chronicle.Connections`) registers; the regular Chronicle client registration does not provide it, so call `AddCratisChronicleConnection` in every host and supply `Cratis:Chronicle:ConnectionString` through trusted configuration. Names in examples are illustrative.

```csharp
using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Workbench;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration["Cratis:Chronicle:ConnectionString"]
    ?? throw new InvalidOperationException("Configure the Chronicle connection.");
builder.Services.AddCratisChronicleConnection(new ChronicleConnectionString(connection));
builder.UseCratisChronicleWorkbench(options => options.Address = "localhost");
await builder.Build().RunAsync();
```

If the application already calls `AddCratisChronicleConnection`, reuse it; add only the Workbench registration. Open `http://localhost:9876/` and verify that the expected store and namespace load. The listener starts in the background: a running application does not prove that the listener bound successfully. Check the host logs for a bind failure if the UI is unreachable; check the host's Chronicle connection if assets load but data does not.

## Listener options

`UseCratisChronicleWorkbench` returns the builder. It applies the `ChronicleWorkbenchOptions` callback first, then binds matching configuration keys from `Cratis:Chronicle:Workbench`. Check deployed settings even when code sets a safe address. To use a different section, replace the registration above with `builder.UseCratisChronicleWorkbench(configSection: "Operations:Console");` and configure that section, for example:

```json
{
  "Operations": {
    "Console": { "Address": "localhost", "Port": 9877, "BasePath": "/operations" }
  }
}
```

- `Address`: absent or empty listens on **all interfaces**; `localhost` binds loopback. A literal IP selects an interface; other hostnames fail startup validation.
- `Port`: defaults to `ChronicleWorkbenchOptions.DefaultPort` (`9876`), independent of the application's port and the kernel's port.
- `BasePath`: defaults to `/`. With the example above, open `http://localhost:9877/operations/`. Verify assets, API requests and live updates through the prefix. The kernel's own prefix is independent.
- `ArcOptions`: defaults to a new `ArcOptions`. To reuse existing Arc settings, assign `options.ArcOptions = applicationArcOptions` in the callback, where `applicationArcOptions` is the configured `Cratis.Arc.ArcOptions` instance. The listener copies only `CorrelationId`, `Tenancy` and `IdentityDetailsProvider`; this is not access control.

For remote access, put an authenticating TLS gateway in front of the listener, block direct access to its port, and verify unauthenticated requests cannot reach either assets or APIs. Anyone who can reach the listener can otherwise use the application's connection.

## Custom API composition only

Do not add these calls alongside the hosted listener; it already composes its API. In a separately secured custom host with Arc and Chronicle services already configured:

- `builder.Services.AddChronicleWorkbenchApi()` registers controller serialization, correlation and HTTP context accessors, and Swagger generation. It does not register the kernel connection or serve the embedded browser files.
- `app.UseChronicleWorkbenchApi()` wires Arc, routing, WebSockets, controller endpoints and Swagger UI. Secure the pipeline before exposing it.
- `WorkbenchApiExtensions.ConfigureSwaggerUI` supplies the Workbench styling when configuring Swagger UI yourself, e.g. `app.UseSwaggerUI(WorkbenchApiExtensions.ConfigureSwaggerUI)` **instead of** adding a second Swagger UI to the Workbench pipeline.
- To prefix MVC controller routes, use `builder.Services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(mvc => mvc.UseRoutePrefix("operations"));`. To supply an `IRouteTemplateProvider` instead of a string, use `mvc.UseRoutePrefix(new Microsoft.AspNetCore.Mvc.RouteAttribute("operations/"))`. Neither form sets the browser asset prefix; prefer `BasePath` for the complete listener.

## Not supported in this SDK

- **Driving Workbench screens from C#:** the hosting package serves the UI; it does not provide browser-control methods for the namespace, store or system actions in the catalog. Use the browser for interactive operations, or a documented CLI command or domain SDK API for automation.
- **Configuring the kernel's listener through `ChronicleWorkbenchOptions`:** set `features.workbench`, `features.api` and `workbench.basePath` on the kernel instead.
