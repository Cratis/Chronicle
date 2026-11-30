<!-- cratis-ai-managed: skills/cratis-multi-service-local-orchestration/references/aspire.md -->
# Aspire AppHost

Add the `Cratis.Chronicle.Aspire` package to the AppHost only. `AddCratisChronicle`
runs the development image in run mode (bundled MongoDB, self-signed TLS, the
well-known development client) and the production image in publish mode.

```csharp
// AppHost/Program.cs
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Cratis.Chronicle.Aspire;

var builder = DistributedApplication.CreateBuilder(args);

var mongo = builder.AddCratisChronicleMongoDB();
var chronicle = builder.AddCratisChronicle(configure: c => c.WithMongoDB(mongo))
    .WithImageTag("latest-development-slim");

AddService<Projects.Ordering>("ordering", "Ordering");
AddService<Projects.Billing>("billing", "Billing");

builder.Build().Run();

void AddService<TProject>(string name, string eventStore)
    where TProject : IProjectMetadata, new() =>
    builder.AddProject<TProject>(name)
        .WithReference(chronicle)
        .WithEnvironment("Cratis__Chronicle__EventStore", eventStore)
        .WithEnvironment("Cratis__MongoDB__Server", mongo.Resource.ConnectionStringExpression)
        .WithEnvironment("Cratis__MongoDB__Database", eventStore)
        .WaitFor(chronicle);
```

Rules behind each line:

- **Use `WithReference(chronicle)` and call `builder.AddCratisChronicle()` in each service.** The default client binding reads `ConnectionStrings:chronicle`, which Aspire fills with its assigned host and port. Remove stale `Cratis:Chronicle:ConnectionString` settings that otherwise override the reference. For a differently named resource, use `builder.AddCratisChronicleUsingConnectionString("events")` for an `events` resource. That name does not select the event store.
- **Set `Cratis__Chronicle__EventStore` per service to match its contract origin.**
  A .NET host can derive an unspecified store from the program identifier or
  entry assembly name, but a shared kernel and cross-store subscriptions need
  the stable names agreed by the services.
- **MongoDB must be a replica set.** `AddCratisChronicleMongoDB()` starts a
  single-node replica set and hands back a connection string with
  `directConnection=true`. Aspire's own `AddMongoDB` is a standalone server:
  Chronicle's observers and observable queries then silently do nothing.
- **Point Arc's read models at the same server.** Each service's `Cratis:MongoDB`
  `Server` is the replica set and `Database` is the service's event-store name,
  the pairing the Stage-rendered scaffold uses.
- **`WaitFor(chronicle)`** orders startup; the client also reconnects on its own.
- The development credentials and explicit slim image tag are local-only. Remove the image tag override when using Aspire publish mode so it selects the production image; configure production storage and certificates separately. Use `cratis-chronicle-deploy-kernel` for production deployment.

To reach the kernel at a fixed address (the CLI default, a browser bookmark), pin
the host port: `chronicle.WithEndpoint("grpc", endpoint => endpoint.Port = 35000);`.
