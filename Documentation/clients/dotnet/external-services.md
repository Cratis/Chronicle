---
title: Register Cratis Chronicle External Services in .NET
description: Register named HTTP, gRPC or database connections in Cratis Chronicle from .NET, with authentication and headers kept outside capture declarations.
---

Cratis Chronicle [External Services](/chronicle/external-services/) are named HTTP, gRPC or database connection settings for an event store. An API capture refers to an HTTP or gRPC service by name. Register a service through `IEventStore.ExternalServices` when you want to configure the connection from .NET rather than enter it in the Workbench.

The HTTP example registers a base URL, bearer token, and tenant header under `CustomersApi`. The database example registers a PostgreSQL connection under `CustomersDb`. Supply `token` and `password` from your application's configuration; they are variables, not literal credentials in the example.

```csharp
// An HTTP service with bearer token authentication and a header
await eventStore.ExternalServices.Register("CustomersApi", _ => _
    .Http("https://api.example.com")
    .WithBearerToken(token)
    .WithHeader("X-Tenant", "acme"));

// A gRPC service, with the same authorization and headers (sent as call metadata)
await eventStore.ExternalServices.Register("Spectrum", _ => _
    .Grpc("https://spectrum.example.com")
    .WithBearerToken(token));

// A gRPC service whose server has no reflection: describe its messages with a descriptor set
await eventStore.ExternalServices.Register("Spectrum", _ => _
    .Grpc("https://spectrum.example.com")
    .WithGrpcDescriptorSetFile("spectrum.desc")
    .WithBearerToken(token));

// A PostgreSQL database service
await eventStore.ExternalServices.Register("CustomersDb", _ => _
    .PostgreSql("db.example.com", "customers", "postgres", password, port: 5432));
```

A gRPC service is described by the server's reflection unless you give a descriptor set: `WithGrpcDescriptorSet(bytes)` or `WithGrpcDescriptorSetFile(path)` with the output of `protoc --descriptor_set_out --include_imports`. `WithGrpcReflection()` goes back to the default. See [gRPC services](/chronicle/external-services/#grpc-services).

Use `WithBasicAuth` or `WithOAuth` instead of `WithBearerToken` when the HTTP service requires a different authorization scheme. The builder also exposes `MsSql` for Microsoft SQL Server connections and `WithOption` for additional connection options. Registering a database connection does not make it an API-polling source; API captures require an HTTP or gRPC service. A capture on a gRPC service names the method to call as its route (`package.Service/Method`) and reads it through the server's reflection, so the server must have gRPC server reflection enabled; see [gRPC services](/chronicle/external-services/#grpc-services).

To authorize without storing a secret, use `WithManagedIdentity(scope, clientId)`. The kernel requests tokens with its own managed or workload identity, and only for an identity, scope and host the operator approved in the kernel's `ExternalServices:ManagedIdentity` options; `clientId` is optional and selects a user-assigned identity. It replaces any other authorization, and a later `WithBearerToken`, `WithBasicAuth` or `WithOAuth` replaces it. See [Managed identity](/chronicle/external-services/#managed-identity).

For OAuth client credentials with a scope, use `WithOAuth(authority, clientId, clientSecret, scope)`. The three-argument overload requests no scope. For Microsoft Entra, the scope is typically `api://<application-id>/.default`. The kernel shares OAuth tokens and applies a current token to each HTTP request, so long-lived clients can refresh expired tokens without being recreated. A `401` response triggers one token refresh and retry.

Registration defines the connection; it does not create or start a capture. Next, use the registered name in a [capture source](captures/declarative.md). An API capture reads the base URL directly unless you configure a route.

## Writing state to an external service

By default an External Service is read only. To let a read model or a reducer store its state in the service, allow writes and declare the named operations a [sink](/chronicle/sinks/external-service/) uses. The external service is the storage: nothing is materialized in Chronicle.

An HTTP service declares each operation with a verb and a route that has `{key}` where the key of the instance goes. The read model is sent as the JSON body unless the operation is declared `WithoutBody()`. There is one typed declaration per verb, so the verb and the [idempotency](/chronicle/external-services/#idempotent-operations) it implies are one decision:

| Role | Declarations |
| --- | --- |
| Upsert | `HttpPutUpsert` (idempotent), `HttpPostUpsert` and `HttpPatchUpsert` (not idempotent unless stated) |
| Remove | `HttpDeleteRemove` (idempotent), `HttpPostRemove` (not idempotent unless stated) |
| Read | `HttpGetRead`, `HttpPostRead` (a read is always safe to repeat) |

```csharp
await eventStore.ExternalServices.Register("CustomersApi", _ => _
    .Http("https://api.example.com")
    .WithBearerToken(token)
    .AllowWrites()
    .HttpPutUpsert("PutCustomer", "/customers/{key}")
    .HttpDeleteRemove("DeleteCustomer", "/customers/{key}", _ => _.WithoutBody())
    .HttpGetRead("GetCustomer", "/customers/{key}"));
```

Each takes an optional callback with the other details of the operation. Where the verb is not the whole story, state it with `Idempotent()` or `NotIdempotent()`: a `POST` whose service honors the `Idempotency-Key` header is idempotent, and a `PUT` that appends is not.

```csharp
await eventStore.ExternalServices.Register("OrdersApi", _ => _
    .Http("https://orders.example.com")
    .AllowWrites()
    .HttpPostUpsert("CreateOrder", "/orders/{key}", _ => _.Idempotent())
    .HttpDeleteRemove("CancelOrder", "/orders/{key}", _ => _.NotIdempotent())
    .HttpGetRead("GetOrder", "/orders/{key}"));
```

`HttpUpsert`, `HttpRemove` and `HttpRead`, which take an `HttpMethod`, keep working and follow the same rule: what is not stated follows the verb.

A gRPC service declares unary methods as `package.Service/Method`, the request message field that takes the key, and, for the upsert, the field that takes the read model. An empty body field means the read model is the request message. A method has no verb to say whether repeating it is safe, so a gRPC write states it with an `ExternalServiceIdempotency`:

```csharp
await eventStore.ExternalServices.Register("CustomersGrpc", _ => _
    .Grpc("https://customers.example.com")
    .AllowWrites()
    .GrpcUpsert("Put", "customers.Customers/Put", keyField: "id", ExternalServiceIdempotency.Idempotent, bodyField: "customer")
    .GrpcRemove("Delete", "customers.Customers/Delete", keyField: "id", ExternalServiceIdempotency.Idempotent)
    .GrpcRead("Get", "customers.Customers/Get", keyField: "id"));
```

The overloads without an `ExternalServiceIdempotency` still compile, and the operation is then treated as not idempotent, so a sink that uses it cannot be replayed. Analyzer [CHR0086](/chronicle/code-analysis/CHR0086/) suggests stating it.

Registration refuses an HTTP operation on a gRPC service and the other way round, an HTTP route without a placeholder, and a gRPC method that is not `package.Service/Method`.

### Composite keys and several parts in a route

A resource addressed by several values uses a placeholder per part of the composite key, in the path and in the query string:

```csharp
.HttpGetRead("GetMember", "/groups/{group}/members/{member}")
.HttpDeleteRemove("DeleteMember", "/groups/{group}/members/{member}?force=true", _ => _.WithoutBody())
```

### Shaping the request and finding the instance

An operation can rename or leave out read model properties, add values, send a patch instead of the read model, and say where in the response the instance is:

```csharp
await eventStore.ExternalServices.Register("GroupsApi", _ => _
    .Http("https://groups.example.com")
    .AllowWrites()
    .HttpPatchUpsert("PatchMember", "/groups/{group}/members/{member}", _ => _
        .WithPatchBody()
        .Idempotent()
        .RenameProperty("display_name", "DisplayName")
        .OmitProperty("Id")
        .WithValue("source", "chronicle"))
    .HttpGetRead("ListMembers", "/groups/{group}/members", _ => _
        .SelectFromResponse("items")
        .MatchResponse("id", "{member}"))
    .HttpDeleteRemove("DeleteMember", "/groups/{group}/members/{member}", _ => _.WithoutBody()));
```

A patch is computed from what differs between the state read back and the desired state, so sending it again changes nothing, which is why the example above states it `Idempotent()`: a `PATCH` is not idempotent by its verb. `WithMergePatchBody()` sends a JSON Merge Patch. `WithValue` adds a property with a fixed value to the body; do not use it for a secret. The `WithEnvironmentValue` method of 19.281.0, which read a value from the environment of the Chronicle server, is removed: registering an operation that still sends a `{env:NAME}` value is refused. Use a stored secret instead. See [External service sink](/chronicle/sinks/external-service/) for the exact behavior.

Name the service and its operations on the read model with `[ExternalServiceSink]`:

```csharp
[ExternalServiceSink("CustomersApi", "PutCustomer", Remove = "DeleteCustomer", Read = "GetCustomer")]
public record Customer(string Name, string Email);
```

To write the same read model to more than one service in a given order, add `[ExternalServiceSinkThen]` for each further service. The number sets the order after the first service. A removal goes in the reverse order, so a resource that depends on another is removed first:

```csharp
[ExternalServiceSink("DirectoryApi", "PutUser", Remove = "DeleteUser", Read = "GetUser")]
[ExternalServiceSinkThen(1, "GroupsApi", "PutMembership", Remove = "DeleteMembership", Read = "GetMembership")]
public record User(string Name, string Group);
```

`Replay` is not stated by default (`ExternalServiceReplay.Derived`): replay is allowed when every write operation the sink uses is idempotent, otherwise the observer that writes the read model is not replayable. With `ExternalServiceReplay.None` it is never replayable. `ExternalServiceReplay.Allowed` adds nothing the operations do not already allow: it is refused at registration when a write operation is not idempotent, so use it only to make the intent explicit. The difference between an idempotent operation, the `Idempotency-Key` header and the replay policy is explained in [Idempotent operations](/chronicle/external-services/#idempotent-operations). See [External service sink](/chronicle/sinks/external-service/) for what the kernel does with the operations.


## Secrets

Store a secret with `eventStore.Secrets` and let an HTTP operation name it. `WithSecretHeader(header, secretName)` sends a header whose value is the secret, and `WithSecretValue(propertyName, secretName)` adds a body property whose value is the secret. The name can hold `{key}`, or a part of a composite key, so each instance is written with its own secret. The kernel resolves the secret when it builds the request, and a service that names a secret that is not stored is refused when it is registered.

```csharp
await eventStore.Secrets.Set("orders-api-key", apiKey);

await eventStore.ExternalServices.Register("OrdersApi", _ => _
    .Http("https://orders.example.com")
    .AllowWrites()
    .HttpPutUpsert("PutOrder", "/orders/{key}", _ => _
        .WithSecretHeader("X-Api-Key", "orders-api-key")
        .WithSecretHeader("X-Customer-Token", "customer-{key}-token")
        .WithSecretValue("client_secret", "orders-client-secret")));
```

`ISecrets` has `Set(name, value, scope)`, `Remove(name, scope)` and `List()`. The scope is `SecretStoreScope.EventStore` (the default), `SecretStoreScope.Namespace` for the namespace of the event store the client uses, or `SecretStoreScope.Global`, which needs an administrator. `List()` returns the name, scope, namespace and time each secret was last set, and nothing else: no client can read a value back. See [Secrets](/chronicle/hosting/configuration/secrets/) for scopes, where the secrets are kept and how rotation works.
