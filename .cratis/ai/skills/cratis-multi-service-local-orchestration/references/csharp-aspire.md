<!-- cratis-ai-managed: skills/cratis-multi-service-local-orchestration/references/csharp-aspire.md -->
# Aspire AppHost for several Cratis services

## Contents

- The AppHost
- The AppHost project
- Service settings
- Avoid host-process port collisions
- What each line is for
- Frontends as resources
- Sign-in and tenancy locally
- Variations
- Chronicle hosting API catalog

## The AppHost

The default: one development-image kernel whose bundled MongoDB replica set also serves
the services' read models. This is the shape Stage renders into `Source/Composition`.
Install `Cratis.Chronicle.Aspire` in the AppHost only, and reference each service project
from the AppHost. Resolve port collisions below before running both projects.

```csharp
// Source/Composition/Program.cs
using Cratis.Chronicle.Aspire;

var builder = DistributedApplication.CreateBuilder(args);

var chronicle = builder
    .AddCratisChronicle()
    .WithEndpoint(targetPort: 27017, name: "mongodb");

var grpc = chronicle.GetEndpoint("grpc");
var mongoDB = chronicle.GetEndpoint("mongodb");
var kernel = ReferenceExpression.Create(
    $"chronicle://chronicle-dev-client:chronicle-dev-secret@{grpc.Property(EndpointProperty.Host)}:{grpc.Property(EndpointProperty.Port)}");
var readModels = ReferenceExpression.Create(
    $"mongodb://{mongoDB.Property(EndpointProperty.Host)}:{mongoDB.Property(EndpointProperty.Port)}/?directConnection=true");

builder.AddProject<Projects.Ordering>("ordering", options => options.ExcludeLaunchProfile = true)
    .WithHttpEndpoint(port: 5101)
    .WithReference(chronicle)
    .WithEnvironment("Cratis__Chronicle__ConnectionString", kernel)
    .WithEnvironment("Cratis__MongoDB__Server", readModels)
    .WaitFor(chronicle);

builder.AddProject<Projects.Billing>("billing", options => options.ExcludeLaunchProfile = true)
    .WithHttpEndpoint(port: 5102)
    .WithReference(chronicle)
    .WithEnvironment("Cratis__Chronicle__ConnectionString", kernel)
    .WithEnvironment("Cratis__MongoDB__Server", readModels)
    .WaitFor(chronicle);

builder.Build().Run();
```

Done when the dashboard shows `chronicle`, `ordering` and `billing` running and each
service connects to the host and port shown for `chronicle`'s `grpc` endpoint.
The example declares the services' HTTP endpoints instead of importing launch
profiles. If existing launch profiles or Kestrel settings already define the
endpoints, configure those to avoid collisions rather than adding duplicates.

## The AppHost project

The AppHost project declares the Aspire AppHost SDK with an explicit version and
references `Aspire.Hosting.AppHost`, `Cratis.Chronicle.Aspire` and every service project.
The `cratis-aspire` template keeps the SDK and `Aspire.Hosting.AppHost` on the same
Aspire version; do the same. Other `Aspire.Hosting.*` integration packages take a version
compatible with it, which for some integrations is a prerelease of that version.

- Creating or repairing an AppHost by hand: take the SDK declaration and the Aspire
  version from a freshly scaffolded AppHost (`dotnet new cratis-aspire`), not from an
  older repository.
- Moving to a newer Aspire: change the SDK version and the `Aspire.Hosting.AppHost`
  version together, then move each integration package to a version compatible with it.

## Service settings

Each service names its own store and read-model database in its own settings, and keeps
the localhost addresses of the kernel-only Compose file, so it behaves the same when
started outside the AppHost:

```json
{
  "Cratis": {
    "Chronicle": {
      "EventStore": "Ordering",
      "ConnectionString": "chronicle://chronicle-dev-client:chronicle-dev-secret@localhost:35000"
    },
      "MongoDB": { "Server": "mongodb://localhost:27017/?directConnection=true", "Database": "Ordering" }
  }
}
```

The AppHost's variables replace both addresses with the ones Aspire assigned; the
database stays the store name because the kernel writes the store's read models there.

## Avoid host-process port collisions

`AddProject` launches host processes on the machine, so they share its ports. Give each
service a distinct HTTP address in its launch profile or `applicationUrl`; two services
left on the same address fail on the second start.

An application built on Arc, Chronicle and Components needs no other listening port. If
a scaffold-generated host still reports port 11111 or 30000 in use when a second host
starts, the scaffold registered infrastructure the application does not configure. Treat
it as a scaffold issue and report it; do not add port settings for it to the application.
Until it is resolved, run those services as isolated containers, each with its own
network namespace and without publishing those ports, as in the Compose reference.

## What each line is for

- **`AddCratisChronicle()`** adds the resource `chronicle` with one `grpc` endpoint on
  container port 35000. Run mode selects the development image; publish mode selects
  the production image; see `cratis-chronicle-deploy-kernel` for storage and certificates.
- **`WithEndpoint(targetPort: 27017, name: "mongodb")`** exposes the bundled replica set.
  `directConnection=true` keeps the driver on the address Aspire gives instead of the
  member's advertised `localhost:27017`, which only resolves inside the container.
- **`Cratis__Chronicle__ConnectionString`** carries the assigned address and the
  development credentials, and outranks the service's settings file. .NET services and
  Node Arc hosts read this key directly; a service on another SDK reads it from its
  environment and passes it to its client. See that SDK's connection guidance for
  the local self-signed certificate. For a trusted server certificate, the .NET
  client uses `skipTlsValidation=false` to require verification.
- **`WithReference(chronicle)`** records the dependency in the dashboard and sets
  `ConnectionStrings__chronicle` (`chronicle://host:port`, no credentials). The .NET
  client falls back to it only while no `Cratis:Chronicle:ConnectionString` is set,
  which is why the explicit variable is the default.
- **Store name in the service, not the AppHost.** A .NET host without one derives a
  name from its program identifier or entry assembly; cross-store subscriptions need
  the stable name the services agreed on.
- **`WaitFor(chronicle)`** waits for Running and, if registered, passing health checks.
  `AddCratisChronicle` adds an endpoint, not a health check. The client reconnects on its own.
- **Non-.NET services** are added as containers or executables with the same two
  variables and `WaitFor(chronicle)`.

## Frontends as resources

The default for a system with several frontends or an ingress: the AppHost starts each
service's Vite dev server too, so one command runs everything. A single service can
keep running its dev server by hand.

Add the `Aspire.Hosting.JavaScript` package to the AppHost, then one resource per frontend:

```csharp
var orderingFrontend = builder.AddViteApp("ordering-frontend", "../Ordering")
    .WithYarn()
    .WithViteConfig(".frontend/vite.config.ts")
    .WithEndpoint("http", endpoint => endpoint.Port = 9000);
```

- **The directory** is the folder holding the frontend's `package.json`, relative to the
  AppHost project. Aspire runs its `dev` script.
- **`WithYarn()`** selects the package manager and installs packages before the dev
  server starts; without it Aspire uses npm. Use the package manager the repository uses.
- **`WithViteConfig`** names the configuration file whenever Vite would not find it on
  its own: a file in another folder, or one in the root of that directory under a
  non-default name. The path is relative to that directory.
- **`AddViteApp` already declares the `http` endpoint** and starts the dev server on the
  port Aspire assigns, by appending `--port` (and `--config`) to the `dev` script. The
  script must therefore forward the appended arguments to Vite: it ends in the `vite`
  command, or in another script that does. That port replaces any `server.port` in the
  Vite configuration.
- **Pin the port** with `WithEndpoint("http", ...)` when the frontend's address must be
  the same on every run; give every frontend a distinct port.
- **Point the dev server's API proxy at its own service.** The Vite configuration's
  proxy targets are separate from Aspire, and the Stage scaffold writes
  `http://localhost:5000` for all of them. With the ports in The AppHost (5101, 5102),
  API requests then reach nothing or the wrong service. Keep the service's resource in a
  variable, pass its endpoint to the frontend, and read it in the Vite configuration:

  ```csharp
  orderingFrontend.WithEnvironment("ORDERING_URL", ordering.GetEndpoint("http"));
  ```

  ```typescript
  const serviceUrl = process.env.ORDERING_URL ?? 'http://localhost:5000';
  // use serviceUrl as the target of every proxy entry
  ```

  The fallback keeps the dev server usable when started by hand. Done when a query from
  the frontend at its Aspire address returns that service's data.

## Sign-in and tenancy locally

Add Cratis AuthProxy to the AppHost when local runs need real sign-in or tenant
resolution; until then, run the services without it. The `cratis-authproxy-configure`
skill owns the wiring: read its `references/aspire.md` for the AppHost methods and
`references/sign-in-providers.md` for the identity provider.

What this topology adds:

- Pass the resources already declared here: the service's project resource to
  `WithBackend` and its Vite resource to `WithFrontend`, under the same service name.
  AuthProxy then takes both addresses from Aspire.
- AuthProxy runs as a container, so the frontend address it receives uses the name
  Aspire gives containers for the host machine, not `localhost`. Vite refuses requests
  for host names it does not know: add `host.docker.internal` and `aspire.dev.internal`
  to `server.allowedHosts` in each fronted Vite configuration, and set `server.host` to
  `true` so the dev server accepts connections from outside the loopback interface.
- Add `WaitFor` on the proxy for each backend and frontend it fronts, and for an identity
  provider that runs as a container resource in the AppHost.
- Declare how the browser selects a service. Pairing resources does not route
  navigation: AuthProxy sends unrouted requests to a service only when it is the sole
  service and declares neither hosts nor a path prefix, or when one unrouted service is
  marked as the default. With Ordering and Billing behind one proxy, give each its own
  host with `WithHosts`, for example `ordering.localhost` and `billing.localhost`; a
  host declared without a port matches every port. Each frontend then stays
  at the root of its origin, where its assets, router and generated Arc proxies already
  expect to be.
- `WithPathPrefix` is not a drop-in alternative. The frontend as scaffolded still requests
  `/api/...` at the root of the origin, which misses the service's prefix. Use it only
  when all of these match the prefix: the frontend's asset base, the router's base name,
  `apiBasePath` on the Arc provider, and the backend, which either serves itself under
  the prefix or has the proxy strip it (`stripPathPrefix: true`).
- Open the application through AuthProxy at the host or path declared for the service
  (the proxy's plain address only for a sole or default service). Requests sent straight
  to the frontend's or the service's own address do not pass through sign-in or tenant
  resolution.

## Variations

- **Reference only**, when every service is .NET and none sets
  `Cratis:Chronicle:ConnectionString`: drop the connection-string variable and keep
  `WithReference(chronicle)` only for the local development kernel, where the client
  can use the built-in development credentials. For a resource not named `chronicle`, the service calls
  `AddCratisChronicleUsingConnectionString("<resource name>")`; that name selects the
  connection string, not the event store.
- **Fixed kernel address** (the CLI default, a bookmarked Workbench): pin the host port
  with `chronicle.WithEndpoint("grpc", endpoint => endpoint.Port = 35000);`. Only one
  such AppHost or kernel can then run at a time.
- **Gate on kernel readiness**, when a service cannot tolerate starting before Chronicle
  is ready. Configure a server PFX issued by a CA trusted by the AppHost process, with a
  SAN for the probe endpoint's host (normally `localhost`). Keep TLS enabled. The generated
  self-signed certificate changes on restart and is not suitable for a trusted probe.
  Replace the Chronicle registration in The AppHost with the following (provide the PFX
  path and password from local configuration, not source control):

  ```csharp
  var chronicle = builder
      .AddCratisChronicle(configure: storage => storage.WithTlsCertificate(pfxPath, pfxPassword))
      .WithEndpoint(targetPort: 27017, name: "mongodb")
      .WithEnvironment("Cratis__Chronicle__Health__Port", "8080")
      .WithEnvironment("Cratis__Chronicle__Health__Exclusive", "true")
      .WithHttpsEndpoint(targetPort: 8080, name: "readiness")
      .WithHttpsHealthCheck("/health/ready", endpointName: "readiness");
  ```

  The PFX must exist when the AppHost starts: a missing file stops the AppHost with
  `CertificateFileDoesNotExist`, which names the configured path and the path it resolved
  to. A relative path resolves against the AppHost project directory.

  Keep `WaitFor(chronicle)` on the services. Use a dedicated HTTPS endpoint rather than
  probing the `grpc` endpoint as HTTP: its Aspire metadata is HTTP but the kernel listener
  is TLS. If the AppHost reports an unhealthy probe, check the mapped HTTPS address, CA
  trust and certificate host name; do not bypass verification.
- **Keep data across runs.** Aspire replaces the kernel container on every run, and the
  bundled database lives in the container's `/data/db` and `/data/configdb`. Add
  `.WithVolume("chronicle-data", "/data/db").WithVolume("chronicle-config", "/data/configdb")`
  to the resource when local data must survive a restart of the AppHost.
- **Separate replica set**, when the database must be its own resource (inspected, kept
  or replaced independently of the kernel). `WithMongoDB` changes only the kernel's
  storage, so also select the slim image or the bundled set still starts:

  ```csharp
  var mongo = builder.AddCratisChronicleMongoDB();
  var chronicle = builder
      .AddCratisChronicle(configure: storage => storage.WithMongoDB(mongo))
      .WithImageTag(ChronicleContainerImageTags.DevelopmentSlimTag);
  // per service: .WithEnvironment("Cratis__MongoDB__Server", mongo.Resource.ConnectionStringExpression)
  ```

  Drop the `mongodb` endpoint from the default; the services' read-model server is now
  `mongo`. Aspire's own `AddMongoDB` starts a standalone server, which Chronicle cannot
  use. Remove the image-tag override before publishing so publish mode selects the
  production image.

## Chronicle hosting API catalog

- `AddCratisChronicle(name, configure)`: create the kernel resource; name it differently only to distinguish it, and use the optional callback to configure the container.
- `AddCratisChronicleMongoDB(name, imageTag)`: add the `<name>-server` replica-set container and return a connection-string resource with `directConnection=true`; the name and MongoDB image tag are optional overrides.
- `WithMongoDB(resource)`: select a MongoDB replica-set connection resource for kernel storage.
- `WithPostgreSql(resource)`: select a PostgreSQL connection resource for kernel storage.
- `WithMsSql(resource)`: select a SQL Server connection resource for kernel storage.
- `WithSqlite(connectionString)`: select SQLite kernel storage; mount its file location if it must persist.
- `WithTlsCertificate(path, password)`: mount a server PFX for a trusted TLS listener; omit the password for an unprotected PFX.
- `WithEncryptionCertificate(path, password)`: mount a PFX for the kernel's encryption certificate configuration; omit the password for an unprotected PFX.
- Both certificate methods resolve a relative path against the AppHost project directory and stop the AppHost with `CertificateFileDoesNotExist` when no file is there.
- `WithHashiCorpVault(endpoint, token)`: use a Vault resource endpoint for compliance encryption keys, with a token provided securely.
- `WithAzureKeyVault(uri)`: use Azure Key Vault for compliance encryption keys with the kernel's Azure identity.
- `IChronicleAspireBuilder.ResourceBuilder`: use the underlying Aspire builder when the callback has no wrapper for a container setting.
- `ChronicleResource.GrpcEndpoint`, `ConnectionStringExpression` and `DefaultGrpcPort`: resolve the assigned endpoint, obtain its credential-free connection URI, or refer to the default internal port.
- `ChronicleContainerImageTags`: use the built-in image, tag, endpoint, environment-variable and certificate-path constants when customizing the resource.
