<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/csharp-http.md -->
# C#: custom endpoints, API description and exception responses

Commands and queries are the default HTTP surface. Use this file only when the host needs something beside them.

## Contents

- Describe the API
- Custom endpoints on the self-hosted listener
- Map an exception to a response

## Describe the API

Pick the one integration that matches the host. Each only describes the surface; none protects it.

| Host | Package | Registration | Document |
| --- | --- | --- | --- |
| ASP.NET Core with Swashbuckle (**default**; included in `Cratis`) | `Cratis.Arc.Swagger` | `builder.Services.AddEndpointsApiExplorer(); builder.Services.AddSwaggerGen(options => options.AddConcepts());` then `app.UseSwagger(); app.UseSwaggerUI();` | `/swagger/v1/swagger.json`, UI at `/swagger` |
| ASP.NET Core with Microsoft's OpenAPI | `Cratis.Arc.OpenApi` | `builder.Services.AddOpenApi(options => options.AddConcepts());` then ASP.NET Core's `app.MapOpenApi();` | `/openapi/v1.json` |
| Self-hosted listener | none (in `Cratis.Arc.Core`) | `app.MapOpenApi(pattern, title, version);` from `Cratis.Arc.OpenApi` | `/openapi.json` by default |

- `AddConcepts()` describes concepts as their primitive, wraps command and query responses in their result types, and adds paging and sorting parameters. It serves nothing by itself.
- `Cratis.Arc.Swagger` and `Cratis.Arc.OpenApi` cannot be installed in the same host, and `Cratis` already brings `Cratis.Arc.Swagger`. A host that needs `Cratis.Arc.OpenApi` references the individual Arc packages instead of `Cratis`.
- `Cratis.Arc.Swagger` requires `Swashbuckle.AspNetCore` 11.0.1 or later. In a Swashbuckle filter of your own, a media type's schema is read-only: replace the media type in `Content` with a new `OpenApiMediaType` instead of assigning its `Schema`.
- `Cratis.Arc.OpenApi` supports hosts targeting .NET 10 only.
- Do not generate clients from these documents: model-bound response schemas are not specific to the returned type. Use the Arc proxy generator for typed clients.
- The self-hosted document lists routes and endpoint metadata without body schemas, is served anonymously, and always describes non-anonymous endpoints as bearer-protected.
- Decide deliberately where a document is published; serve it only in development unless it is meant to be public.
- `[ExcludeFromDiscovery]` commands and queries are left out of every document.

## Custom endpoints on the self-hosted listener

An ASP.NET Core host maps extra endpoints with ASP.NET Core itself. `ArcApplication` has `MapGet` and `MapPost` (`Cratis.Arc`) for a health check or webhook:

```csharp
using Cratis.Arc;
using Cratis.Arc.Http;

app.UseCratisArc();
app.MapGet("/health", context => context.Write("OK"),
    new EndpointMetadata(Name: "Health", AllowAnonymous: true));
```

The handler is `Func<IHttpRequestContext, Task>`. Paths are literal: there are no route parameters, so pass an identifier as a query value. A custom endpoint runs no command or query pipeline, so it gets none of their validation or authorization.

| `IHttpRequestContext` member | Purpose |
| --- | --- |
| `Query`, `Headers`, `Cookies`, `Path`, `Method`, `Host`, `IsHttps` | The request. Treat every value as untrusted. |
| `ReadBodyAsJson(type)` | Read the JSON body. |
| `User`, `RequestServices`, `RequestAborted`, `Items` | Authenticated principal, request scope, cancellation and per-request state. |
| `SetStatusCode`, `SetResponseHeader`, `AppendCookie`, `RemoveCookie`, `ContentType` | Shape the response. |
| `Write`, `WriteBytes`, `WriteStream`, `WriteResponseAsJson(value, type)` | Write the body. |

| `EndpointMetadata` member | Purpose |
| --- | --- |
| `Name` (required), `Summary`, `Tags`, `RequestBodyType`, `ResponseType` | Describe the endpoint in the API document. |
| `AllowAnonymous` | Lets the request through without credentials and skips the role check. Authentication handlers still run, so `User` is set when the caller did sign in. |
| `RequireAuthentication` | Throws `AuthenticationRequiredWithoutHandlers` when the host has no authentication handler. Set it on every private endpoint: without handlers, an endpoint that only leaves `AllowAnonymous` off is served to anyone. |
| `Roles` | Comma-separated; the caller needs one of them, else 403. |
| `ExcludeFromApiDescription` | Leaves the endpoint out of the API document. |
| `EndpointGroup`, `ServesEveryEndpointGroup` | Serve the endpoint only on a group's ports, or on every port. |

Role checks here are not Arc authorization policies: check any further permission in the handler, or call the command or query pipeline from it.

## Map an exception to a response

By default an unhandled exception becomes a failed result with status 500. When a failure category needs a public meaning, add a class implementing `IExceptionResponseMapper` (`Cratis.Arc.Exceptions`). It is discovered automatically and may take constructor dependencies.

```csharp
public sealed class MaintenanceResponses : IExceptionResponseMapper
{
    public bool TryMap(Exception exception, [NotNullWhen(true)] out ExceptionResponse? response)
    {
        response = exception switch
        {
            MaintenanceInProgress => new ExceptionResponse(
                HttpStatusCode.ServiceUnavailable,
                "maintenance_in_progress",
                new Dictionary<string, string> { ["Retry-After"] = "30" }),
            _ => null
        };
        return response is not null;
    }
}
```

`MaintenanceInProgress` is an application exception.

- The result gets `errorCode`, the status and the header. It is still a failed result with the generic exception message and no stack trace, also when exception details are exposed.
- Allowed: a status from 400 to 599, a code of 1 to 128 letters, digits, `.`, `_` or `-`, and only the `Retry-After` header. Anything else is discarded and the default failure is used.
- Use constant codes. Never derive a code from an exception message, tenant or connection detail.
- Mappers have no order: make their exception types disjoint. A mapper that throws falls back to the default failure.
- Validation, authorization and command exception mappings (`ICommandExceptionMapper`) run first and are not remapped.
- A stream that has already started (server-sent events, WebSocket) carries the code but cannot change status or headers. MCP tools report it as `outcome.errorCode`.
- A mapped 503 does not make any Arc client retry. The caller decides whether a retry is safe.
