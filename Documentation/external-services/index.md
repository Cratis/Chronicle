---
title: Cratis Chronicle external-service connections
description: Cratis Chronicle External Services store named HTTP, gRPC and database connections per event store, keeping connection details out of capture declarations.
---

<a id="external-services"></a>

An External Service in Cratis Chronicle is a named HTTP, gRPC or database connection owned by an event store. Configure one before defining an API [capture](../captures/index.mdx) so the capture can refer to a name instead of carrying the service's URL and authentication. A service is read only unless you allow writes: with [write operations](#write-operations), a read model or reducer can also be [stored in it](../sinks/external-service.mdx).

## Why External Services

When several captures read the same API, they can reference one External Service. The service holds the base URL, credentials, and headers; each capture chooses its route and polling interval. Register that connection as `CustomersApi`, for example, then reference it with `api CustomersApi` without copying its authentication credentials into each declaration.

## Endpoint types

Choose the endpoint type for the system you want to connect to. Each External Service has one endpoint:

| Type | Connection settings | Used to create |
| --- | --- | --- |
| HTTP | Base URL, authorization (None / Basic / Bearer / OAuth), and headers | An HTTP client target |
| gRPC | Base URL, authorization (None / Basic / Bearer / OAuth), and headers (sent as call metadata) | A gRPC channel a capture calls a method on |
| MSSQL | Host, port, database, username, password, and options | A Microsoft SQL Server connection string |
| PostgreSQL | Host, port, database, username, password, and options | A PostgreSQL connection string |

API captures require an HTTP or gRPC endpoint. Registering a database connection does not make it an API-polling source. For database endpoints, Chronicle builds the connection string through a provider-specific `IFormDatabaseConnectionString` formatter, discovered by convention.

### Connection string formation

For a database endpoint, the connection string is built from the configured fields:

- **MSSQL** → `Server=<host>[,<port>];Database=<db>;User Id=<user>;Password=<pw>;<options...>`
- **PostgreSQL** → `Host=<host>;[Port=<port>;]Database=<db>;Username=<user>;Password=<pw>;<options...>`

When the port is left unspecified (`0`), the provider default is used and the port is omitted from the connection string.

## Configuring External Services

In the Workbench, open the event store that will use the connection and go to **General → External Services**. Add a service, give it a name, and choose its endpoint type.

For HTTP, enter the base URL and choose an authorization type from the table below. For MSSQL or PostgreSQL, enter the host, database, and any required username and password. The port is optional. After adding the service, confirm its name and endpoint in the service list; you can also view details or remove a selected service there.

Passwords, bearer tokens, and OAuth client secrets are write-only in the Workbench: the read model used to list services does not return those credential fields. Configured headers and database provider options are included in that read model.

To register connections from application code, follow [Registering External Services from code](/chronicle/clients/dotnet/external-services/) in the .NET client docs. Use that registration API for additional HTTP headers or database provider options; the Workbench form does not expose those fields.

### HTTP authentication

Choose the authorization type expected by the API:

| Authorization type | What to supply | How Chronicle authenticates |
| --- | --- | --- |
| None | No authorization credentials | No authorization header is added by this setting |
| Basic | Username and password | Sends an HTTP Basic authorization header |
| Bearer | Access token | Sends the supplied token in a Bearer authorization header |
| OAuth | Authority, client ID, client secret, and optional scope | Discovers the token endpoint from the authority and requests a token using the client-credentials grant |

OAuth uses the application's credentials, without an interactive user sign-in. Its discovery and token requests follow the HTTP capture destination policy below, so include the identity and token hosts when configuring host approvals.

## gRPC services

A gRPC External Service is registered like an HTTP one: its base URL (`https://spectrum.example.com` or `http://spectrum:50051`), an authorization type, and headers, which Chronicle sends as call metadata. A capture on it names the method to call instead of an HTTP route, and Chronicle reads what the method answers. A service that allows writes can also be the [storage of a read model](#write-operations).

Chronicle calls the method **without the service's generated types**, so it needs a description of the method's messages. There are two sources, chosen per External Service:

| Schema source | Where the description comes from | Use it when |
| --- | --- | --- |
| **Reflection** (the default) | The server's [reflection service](https://github.com/grpc/grpc/blob/master/doc/server-reflection.md) (v1, and v1alpha for older servers) | The server has gRPC server reflection enabled |
| **Descriptor** | A protobuf descriptor set the client registers with the service | The server does not expose reflection, which many teams switch off in production |

An External Service registered without a schema, by any client, uses reflection, as before. With a **descriptor**, Chronicle builds the method from the registered set and never asks the server for anything but the method itself, so the server needs no reflection. Write the set with `protoc --descriptor_set_out=spectrum.desc --include_imports spectrum.proto`: it must contain the service and every file it imports. The set is a snapshot of the `.proto` the client has: **what the client registers is what Chronicle reads with**. Register it again when the service changes (clients do on every connection), and the next poll uses the new set. Fields the set does not know are not read, and a capture on a route the set lacks is refused when the capture is registered.

The call is made with an empty request message, which suits list-style methods such as `FindParameters`; the declaration language has no setting for a request body yet.
A **unary** or **server-streaming** method can be captured; a method that streams from the client cannot. Each response message becomes JSON the capture's `\$.path` expressions read, with the property names the fields have in the `.proto` file (`maker_name`), 64-bit integers as numbers, enums by name, `bytes` as base64, maps as objects, and `google.protobuf.Struct`, `Timestamp` and `Duration` as the JSON they stand for. A response whose only field is a repeated message is a page of items, which is how a service streams a list in chunks, and each element is one item; any other response is one item.

```cdl
capture Parameters
  source api
    api Spectrum   # a gRPC External Service
    route spectrum.Parameters/FindParametersStream
    poll 5m
  key time_series_id
  ...
```

The route is `package.Service/Method`. Everything that applies to HTTP services applies to gRPC ones: the authorization is sent with every call, and the destination policy below approves the host before Chronicle connects to it.

## Write operations

A service is read only until you allow writes. Allowing writes adds a write part to the service: a per-service permission and named operations a [sink](../sinks/external-service.mdx) refers to. An operation has a role:

| Role | What it does |
| --- | --- |
| `Upsert` | Creates or replaces the state of one instance |
| `Remove` | Removes one instance. Without a `Remove` operation, removals are refused |
| `Read` | Reads one instance back, so the previous state of a read model or reducer comes from the service. A sink needs one |

An HTTP operation has a verb, a route relative to the base URL with `{key}` where the key goes, optional headers and a body (`ReadModel` sends the read model as JSON; `None` sends nothing). A gRPC operation is a unary method (`package.Service/Method`), the request field that takes the key (`KeyField`) and the field that takes the read model (`BodyField`; empty means the read model is the request message). Streaming methods are refused.

Writes need the permission on the service (`AllowWrites`, default `false`). They also go through the `ExternalServices` [destination policy](#http-capture-destination-policy) below, exactly as capture polling does, so a host that is not approved is not written to. Every call carries a stable idempotency key and the correlation id: `Idempotency-Key` and `X-Correlation-Id` headers for HTTP, `idempotency-key` and `x-correlation-id` metadata for gRPC.

### Captured and written

A service can be both captured and written. That is allowed, and Chronicle protects against the state it wrote coming back through the capture: see [Echo protection](../sinks/external-service.mdx#echo-protection). Screenplay models report an informational diagnostic for such a service, since the two directions form a loop that is only safe because of that protection.

## Custom header visibility

Custom header values are write-only: configure them when registering an HTTP service. List and observable queries return `HeaderValuesSet`, a map of header names to whether a non-empty value is configured. Whitespace counts as a value; an empty string does not. The compatibility `Headers` map retains the names but contains only empty strings. Workbench shows these names and value-set indicators, never the values.

This filtering applies when a definition is read, including definitions stored before the upgrade; no migration or replay is needed. HTTP delivery still uses the configured values. Registration remains a full replacement, not a header patch: do not re-register a query result as configuration, since redacted values cannot restore the originals. Workbench header editing is not available in this version.

An older Kernel still returns legacy header values until upgraded. Upgrade every Kernel serving queries to protect list and observable responses during a rolling deployment.

## HTTP capture destination policy

Before polling an HTTP or gRPC service, configure which destinations the Kernel may call. HTTP and gRPC captures use the `ExternalServices` destination policy, independently of `Webhooks`: approving a webhook host does not approve a capture source or its OAuth hosts.

Put the section at the top level of `chronicle.json`:

```json
{
  "externalServices": {
    "validation": "BlockLocalAddresses",
    "allowedHosts": ["api.example.com"],
    "eventStoreAllowedHosts": {
      "orders": ["orders-api.internal"]
    }
  }
}
```

`Validation` defaults to `Warn` in Development builds and `BlockLocalAddresses` otherwise. Choose a mode for your deployment:

| Mode | Behavior |
| --- | --- |
| `Warn` | Reports policy violations without blocking requests, except for unapproved cloud metadata addresses |
| `BlockLocalAddresses` | Blocks unapproved loopback (including mapped IPv4), IPv4 link-local `169.254/16`, IPv4 unspecified `0/8`, IPv6 link-local `fe80::/10`, and IPv6 unspecified `::`; warns about HTTP, missing host approval, and other private or special destinations |
| `BlockPrivateAddresses` | Also blocks other unapproved private or special addresses |
| `Enforce` | Blocks every policy violation, including HTTP and missing host approval |

Cloud metadata addresses require explicit host approval in every mode. Never approve metadata hosts in normal deployments. In the Development runtime environment, loopback and `host.docker.internal` have a development-host exception to host and address restrictions. HTTP is permitted for loopback in that environment; other hosts require `AllowInsecureHttp` to satisfy the HTTPS check. That setting defaults to `false` and is ignored outside Development.

`AllowedHosts` accepts exact hosts and wildcard subdomains such as `*.example.com`; the wildcard does not match the apex domain `example.com`. An `EventStoreAllowedHosts` entry replaces the global list, even when the entry is empty. In the example above, the `orders` store uses only `orders-api.internal` as its approved host. Add any required OAuth hosts to that store's list too.

Explicit approval permits a host's private addresses but does not waive the HTTPS check. Environment variable names start with `Cratis__Chronicle__ExternalServices__`, for example `Cratis__Chronicle__ExternalServices__Validation`.

Every capture request carries its event store. A route resolves against the External Service URL and must stay on the same origin: the same scheme, host, and port. Chronicle refuses a route to another origin before sending the request, keeping the service's authentication and headers on that service.

Redirects and system proxies are disabled, and DNS is validated when each connection opens. Requests to explicitly approved hosts close their connections after each request, even if the host currently resolves publicly. This prevents one event store's approval from being reused by another. Unapproved public destinations retain connection pooling in modes that permit them.

The policy covers HTTP capture polling and its OAuth discovery and token requests, not database endpoints. Before upgrading a deployment with local capture APIs, explicitly approve trusted hosts or select `Warn` as a migration setting. Review other private-network hosts before choosing `BlockPrivateAddresses` or `Enforce`. Use the [Kernel options reference](../configuration/chronicle-options.mdx#externalservices-kernel) to configure these settings.

## Using External Services from captures

Once the HTTP or gRPC service is registered and its destinations are permitted, reference its name in the capture's API source. This excerpt uses `CustomersApi` for the connection and authentication, then selects `/customers` as the route to poll every five minutes:

```cdl
capture Customers
  source api
    api CustomersApi   # references the "CustomersApi" External Service
    route /customers
    poll 5m
  key customerId
  ...
```

Continue with [Capture Declaration Language](../captures/capture-declaration-language/index.md) to add append rules that define the events to emit when source data changes. Registering the External Service alone does not create or start a capture.
