<!-- cratis-ai-managed: skills/cratis-chronicle-deploy-kernel/references/csharp.md -->
# Declare a Chronicle kernel in a .NET Aspire AppHost

Use the container instructions unless the solution already orchestrates resources with Aspire. In that case, install `Cratis.Chronicle.Aspire` in the **AppHost**, not the service consuming Chronicle. Have a container runtime running and add a project reference from the AppHost to the service. Names below are illustrative.

```csharp
using Aspire.Hosting;
using Cratis.Chronicle.Aspire;

var builder = DistributedApplication.CreateBuilder(args);
var kernel = builder.AddCratisChronicle();
builder.AddProject<Projects.DispatchApi>("dispatch-api")
    .WithReference(kernel)
    .WaitFor(kernel);
builder.Build().Run();
```

Run the AppHost. Expect a `chronicle` resource running `cratis/chronicle:latest-development` with bundled MongoDB. The referenced project receives `ConnectionStrings:chronicle`; use that address, not `localhost:35000`. If the setting is absent, check `WithReference` and the resource name. `AddCratisChronicle(name: "dispatch-store")` changes the connection-string name too. Publishing selects `latest` instead: supply external storage, certificates and administrator configuration as in Shared deployment. Publishing does not provision those for you.

## Configure the resource

Replace the `kernel` declaration above to run a slim development kernel with a separate MongoDB. The helper creates a `mongodb-server` container, initializes single-node replica set `rs0` and returns the `mongodb` connection-string resource (`directConnection=true`). Use the optional `name` for another instance, `imageTag` only to override the helper's MongoDB image tag. This topology is for development, not high availability.

```csharp
var mongo = builder.AddCratisChronicleMongoDB();
var kernel = builder.AddCratisChronicle(configure: c => c.WithMongoDB(mongo))
    .WithImageTag("latest-development-slim");
```

Pick **one** event storage engine. These alternatives go inside `configure: c => ...`. The SQL and MongoDB helpers consume Aspire resources implementing `IResourceWithConnectionString`; they configure the connection, not the database infrastructure.

| Need | Configuration expression |
| --- | --- |
| Existing PostgreSQL database | `c.WithPostgreSql(builder.AddConnectionString("dispatch-postgres"))` |
| Existing SQL Server database | `c.WithMsSql(builder.AddConnectionString("dispatch-sql"))` |
| File-backed SQLite | `c.WithSqlite("Data Source=/data/dispatch.db")`; mount writable persistent storage at `/data` if data must survive replacement |

For a secured kernel, chain `c.WithTlsCertificate("certs/service.pfx", tlsPassword).WithEncryptionCertificate("certs/keys.pfx", keyPassword)`. TLS protects the connection; the encryption certificate protects key material. Supply passwords from secrets; omit the password for a passwordless file. Relative paths resolve against the AppHost directory. Both files must exist when the callback runs; the helper mounts each read-only and replaces the prior mount for that certificate role.

For external **compliance key storage**, choose `c.WithHashiCorpVault(vault.GetEndpoint("http"), vaultToken)` for a Vault resource with that named endpoint and a token supplied from secrets, or `c.WithAzureKeyVault("https://dispatch-keys.vault.azure.net/")` for an Azure vault accessible to the kernel identity. Neither method configures event storage.

For other container settings, `c.ResourceBuilder.WithEnvironment("Cratis__Chronicle__Storage__Type", "InMemory")` illustrates setting a kernel option inside the callback (volatile storage for disposable runs only). The same Aspire container extensions work on the returned `kernel` builder. Do not override the same setting in multiple places.

## Endpoint and SDK boundaries

- `AddCratisChronicle` constructs a `ChronicleResource(name)` and wires its image and named `grpc` HTTP endpoint. Inspect `kernel.Resource.GrpcEndpoint` for the Aspire endpoint reference; `ChronicleResource.DefaultGrpcPort` is the **target** port, 35000, not a guaranteed host port.
- `kernel.Resource.ConnectionStringExpression` resolves to `chronicle://<allocated-host>:<allocated-port>`. It carries no credentials; a referenced resource alone does not authenticate a production client.
- **Not supported in this SDK:** deploying or tuning the running kernel from the application client. Configure the kernel process using the Configuration catalog; apply settings through container environment or mounted configuration. Use the operator procedures for probes, backup, restore and upgrade. The AppHost helpers describe deployment resources, not live administration APIs.
- **Not supported in this SDK:** a dedicated Aspire method per kernel option (including in-memory storage, administrator setup, and previous encryption certificates). Use ordinary Aspire environment and mount configuration for these; use deployment secret management for sensitive values.
