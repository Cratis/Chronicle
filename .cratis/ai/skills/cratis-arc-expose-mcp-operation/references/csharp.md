<!-- cratis-ai-managed: skills/cratis-arc-expose-mcp-operation/references/csharp.md -->
# Expose an Arc operation as an MCP tool in C#

## Contents

- Packages
- Host setup
- Development PAT adapters
- Mark operations
- Declare in code instead
- Scopes
- Check the scope boundary
- Connect a client
- Test with MCP Inspector
- Receiver options
- Curated tools
- Tool authorizers
- Inspect the catalog
- Refusals from host middleware
- Server-registered tools
- Diagnose a tool call
- Not supported in this SDK

Names in the examples (`dispatch`, `Delivery`, `ScheduleDelivery`) are illustrative.

## Packages

Reference `Cratis.Arc.Mcp` and `Cratis.Arc.PersonalAccessTokens` from the host project. Neither comes with `Cratis.Arc`.

## Host setup

```csharp
using Cratis.Arc;
using Cratis.Arc.Mcp;
using Cratis.Arc.PersonalAccessTokens;

const int capabilityPort = 5001;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5000", $"http://localhost:{capabilityPort}");

builder.AddCratisArc(
    options => options.EndpointGroups.Assign("capabilities", capabilityPort),
    configureBuilder: arc => arc
        .WithCapabilities()
        .WithPersonalAccessTokens(
            new PatOptions("stage-dispatch") { AllowedScopes = ["dispatch:read", "dispatch:write"] },
            callers => callers
                .ForResource("https://dispatch.example.test", "dispatch", "production")
                .UsePersonDirectory<DispatchPeople>())
        .WithMcp(mcp => mcp.Configure(options => options.ApplicationName = "dispatch")));

var app = builder.Build();
app.UseCratisArc();
app.MapArcMcp();
app.Run();
```

- `EndpointGroups.Assign` only assigns the port; the listener for it must be bound separately, as `UseUrls` does here. The endpoint is `/mcp` on that port and is not served on the default port.
- `WithCapabilities()`, the port assignment and `WithMcp(...)` may come in any order; a missing one fails startup.
- `PatOptions`: the format key must be `direct`, `studio` or `stage-<app>` (1 to 48 lowercase letters, digits or `-`, not starting or ending with `-`). `AllowedScopes` is the ceiling for every PAT, so it must contain each scope a tool requires.
- `ForResource(resource, audience, environment)` must match what the issuer binds into the credential. `DispatchPeople` is the application's person directory.
- Production also registers `IPatAuthority`, `IPatRecoveryEpoch` and `IPatPolicy`; without them every issuance and verification is refused. Their contracts, and the rest of the verified-caller installation, belong to `cratis-arc-host-application`.
- When the same host also receives signed browser callers (for example to issue PATs through `IPersonalAccessTokens.Issue`), add `.UseSignedForwardedIdentityV2(...)` and `.AllowPersonalAccessTokenCallers()` inside the same callback. A second `WithVerifiedCallers` installation is rejected.
- `McpOptions.Profile` only selects which verified credential kind the endpoint admits. The PAT installation above verifies PATs only; choosing `OAuthOnly` or `Combined` installs no OAuth verifier.
- If the host sets `CapabilitiesOptions.GatedEndpoints`, that selection is kept and `WithMcp` adds the MCP endpoint to it; otherwise the whole capabilities port is gated.

## Development PAT adapters

In the Development environment only, replace the three production adapters with process-local ones:

```csharp
using Cratis.Arc.PersonalAccessTokens.Development;

arc.WithPersonalAccessTokens(/* as above */)
   .UseDevelopmentPersonalAccessTokenAdapters();
```

Credentials live in memory and vanish on restart. Startup throws outside Development. Do not combine them with production adapters. They do not issue tokens: issuing still goes through `IPersonalAccessTokens.Issue(lifetime, scopes)` for a signed-in person. On the result, `Token.Reveal()` returns the token once; `Token` is null and `RefusalCode` is set when issuance is refused.

## Mark operations

```csharp
using System.ComponentModel;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Mcp;
using Cratis.Arc.Queries.ModelBound;

[Command]
[ExposeOverMcp("schedule_delivery", Description = "Schedules a delivery to an address.")]
public record ScheduleDelivery([property: Description("Street address to deliver to.")] string Address)
{
    public void Handle() { /* existing handler */ }
}

[ReadModel]
public record Delivery(string Address, string Status)
{
    [ExposeOverMcp("list_deliveries", Description = "Lists deliveries, optionally filtered by status.")]
    public static IEnumerable<Delivery> AllDeliveries([Description("Only deliveries with this status.")] string? status = null) => [];
}
```

- `[ExposeOverMcp]` goes on the command type or on a public query method of the read model. It is not inherited and can be applied once per target. `Description` is required; a blank one fails startup.
- `[Description]` (`System.ComponentModel`) on a command property or a query parameter becomes that argument's `description` in the input schema. On a positional record parameter target the property (`[property: Description(...)]`), because the command schema reads properties.
- Arguments use the names Arc's JSON options produce (`address`, `status`); the input schema in the `tools/list` response shows them, and anything undeclared is refused.
- A query argument is a scalar, or an array for a collection parameter. A query that supports paging also takes `page` and `page_size`.
- A command with `[RequiresApproval]` cannot be exposed. Streaming query results (`ISubject<T>`, `IAsyncEnumerable<T>`) are refused as tools.

Observable result: `tools/list` returns both tools to a caller holding both scopes. `tools/call` returns a JSON object, as text and as `structuredContent`, with `outcome` (`isSuccess`, `isAuthorized`, `reason`, `isRetryable`, `isValid`, `validationResults`) and `response` for a command, or `data` and `paging` for a query.

## Declare in code instead

Use this when the operation type cannot carry the attribute, for example when it comes from another assembly:

```csharp
arc.WithMcp(mcp => mcp
    .Configure(options => options.ApplicationName = "dispatch")
    .Expose<ScheduleDelivery>("schedule_delivery", "Schedules a delivery to an address.")
    .ExposeQuery<Delivery>(nameof(Delivery.AllDeliveries), "list_deliveries", "Lists deliveries."));
```

`ExposeQuery<TReadModel>` throws when the read model declares no method with that name. Use one route per tool: a name declared twice fails startup.

## Scopes

Queries require `McpOptions.ReadScope` and commands `McpOptions.WriteScope`. Add further required scopes with `[RequiresScope]` from `Cratis.Arc.Authorization`; it is repeatable and every scope must be held:

```csharp
[Command]
[RequiresScope("dispatch:cancel")]
[ExposeOverMcp("cancel_delivery", Description = "Cancels a scheduled delivery.")]
public record CancelDelivery(Guid DeliveryId)
{
    public void Handle() { }
}
```

For a command the attribute is read from the command type and its `Handle` method; for a query from the read model, the performer type and the query method. Add each such scope to `PatOptions.AllowedScopes`, or startup logs warning `5103` and no PAT can use the tool.

`AllowedScopes` can never hold a blank scope, a scope with `*` or a scope with an `admin` or `approve` segment (any letter case; segments split on `:`, `.`, `/` and `-`): adding one throws when PAT support is configured. A blank `[RequiresScope]` fails startup. A tool may require a `*`, `admin` or `approve` scope, but no PAT can then satisfy it; with PAT support installed, startup logs warning `5103` for each scope of a tool that has no required or alternative set fully on the allowed list. Holding every scope is necessary, not sufficient: the operation's own authorization and validation and any tool authorizers still run.

## Check the scope boundary

Pass the token on standard input so it stays out of the process list and shell history:

```bash
printf 'Authorization: Bearer %s\n' "$PAT" | curl -s http://localhost:5001/mcp \
  -H @- \
  -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}'
```

A token holding only `dispatch:read` lists `list_deliveries` and not `schedule_delivery`. Call a tool with `{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"list_deliveries","arguments":{}}}`. Calling `schedule_delivery` with the read-only token returns 403 `insufficient_scope`. When the result differs, read [Diagnose a tool call](csharp-diagnose-tool-call.md).

## Connect a client

The endpoint speaks MCP streamable HTTP: a client posts JSON-RPC to the mapped path on the capabilities port and sends `Authorization: Bearer <token>`. Under the default `PatOnly` profile, give a command-line or IDE client the endpoint URL and a PAT holding the scopes it needs. Prompt for the token or read it from the environment; never commit it.

Claude Code:

```bash
claude mcp add --transport http dispatch https://dispatch.example.test:5001/mcp \
  --header "Authorization: Bearer $PAT"
```

Visual Studio Code, in `.vscode/mcp.json`:

```json
{
  "inputs": [
    { "type": "promptString", "id": "dispatch-pat", "description": "Dispatch token", "password": true }
  ],
  "servers": {
    "dispatch": {
      "type": "http",
      "url": "https://dispatch.example.test:5001/mcp",
      "headers": { "Authorization": "Bearer ${input:dispatch-pat}" }
    }
  }
}
```

Claude Desktop can connect through the `mcp-remote` bridge, which takes the endpoint URL and the header as arguments and reads the token from its environment:

```json
{
  "mcpServers": {
    "dispatch": {
      "command": "npx",
      "args": [
        "mcp-remote",
        "https://dispatch.example.test:5001/mcp",
        "--header",
        "Authorization: Bearer ${PAT}"
      ],
      "env": { "PAT": "<your token>" }
    }
  }
}
```

This file then holds the token: keep it in the user's own Claude Desktop configuration, never in a repository.

A hosted connector, where a service calls the endpoint on a user's behalf, cannot be handed a PAT. It needs OAuth: choose `McpProfile.OAuthOnly` or `Combined` and set the public origin, resource and authorization servers in Receiver options. Arc verifies the grants; your own authorization server issues the tokens.

## Test with MCP Inspector

MCP Inspector is a visual MCP client. Use it to check tool descriptions, input schemas and scope filtering before connecting an agent; use the scripted calls in Check the scope boundary when the check must be repeatable.

1. Start the application with the `PatOnly` or `Combined` profile and PAT verification installed, then issue a PAT holding only the scopes under test through the application's own issuance flow. `OAuthOnly` refuses every PAT, even a valid one, with 401; test that profile with an OAuth grant instead.
2. Start the Inspector with `npx @modelcontextprotocol/inspector`.
3. Choose the Streamable HTTP transport, enter the endpoint URL (for example `https://dispatch.example.test:5001/mcp`) and add the header `Authorization` with the value `Bearer <token>`.
4. Connect and list the tools. With a token holding only the read scope, confirm that command tools are absent.
5. Call the mapped query `list_deliveries` and read `outcome` and `data` in the result, not just whether the call returned. A curated tool returns whatever its source defines, so it need not carry an `outcome`.

If the Inspector is refused with 403 `origin_not_allowed`, it sent a browser `Origin` header that the receiver does not allow:

- Set the `Cratis.Arc.Mcp` log category to Debug. Event `5101` then logs the refused origin and the reason. Do not assume the Inspector's port.
- Act on the reason. "Origin is not allowed" means one well-formed origin that is not in the list: add it only if it is the Inspector you started and trust. A malformed origin or multiple `Origin` values is a fault in the request: fix the client or the proxy in front of it rather than adding an entry.
- The log shows the first value only, without control characters and cut at 200 characters. When it may be cut, read the full `Origin` of the request that reaches the endpoint before adding it, and never allowlist a cut value. The browser developer tools show it only when the browser calls the endpoint directly; when the Inspector's proxy sends or rewrites the header, inspect the request the proxy sends to the endpoint instead.
- Add that single origin for the test run, and remove it when you finish. Production `AllowedOrigins` stays empty unless a real browser client needs an entry.

```csharp
mcp.Configure(options => options.AllowedOrigins.Add("<the refused origin>"));
```

- When the Inspector connects through its own proxy process, the proxy makes the request and may send no `Origin` header. A request without one passes the origin check, so no entry is needed; it must still present a valid credential.
- The capabilities port is a separate listener. With a local development certificate, make the Inspector's process trust it, or test against an `http` loopback URL.

The rules for an origin value are under Receiver options.

## Receiver options

Set these in `mcp.Configure(options => ...)`. All are members of `McpOptions`.

| Member | Default | Use |
|---|---|---|
| `ApplicationName` | none | PAT challenge realm; derives `<name>:read` and `<name>:write`. |
| `ReadScope` | `<ApplicationName>:read` | Scope every query tool requires. |
| `WriteScope` | `<ApplicationName>:write` | Scope every command tool requires. |
| `WriteScopes` | empty | Further scopes that qualify a curated write tool. No blanks, repeats or the read scope. |
| `Profile` | `McpProfile.PatOnly` | `OAuthOnly` or `Combined` to accept OAuth grants. |
| `Path` | `/mcp` | Endpoint path; must start with `/`. |
| `PublicOrigin` | none | External origin. Required for the OAuth profiles; always an allowed browser origin. |
| `AllowedOrigins` | empty | Further browser origins accepted in the `Origin` header. |
| `Resource` | none | Required for the OAuth profiles: `PublicOrigin` plus `Path`. |
| `AuthorizationServers` | empty | Required for the OAuth profiles: at least one issuer URL. |
| `ScopesSupported` | read scope plus all write scopes | Scopes advertised in protected-resource metadata. |
| `MaxRequestBodySize` | 1 MiB | Request body limit in bytes; must be positive. |
| `ExclusiveTools` | `true` | `false` also serves tools registered directly on the MCP server. |

Origins and authorization servers use `https`, or `http` for loopback only, without user info, query or fragment; an origin also has no path. An invalid member throws `McpOptionsInvalid` at startup.

```csharp
mcp.Configure(options =>
{
    options.ApplicationName = "dispatch";
    options.Profile = McpProfile.Combined;
    options.PublicOrigin = "https://dispatch.example.test";
    options.Resource = "https://dispatch.example.test/mcp";
    options.AuthorizationServers.Add("https://identity.example.test");
    options.AllowedOrigins.Add("https://console.example.test");
    options.WriteScopes.Add("dispatch:reroute");
});
```

## Curated tools

Implement `IMcpToolSource` only for a tool that is not one command or query, and register it with `AddToolSource<TSource>()`:

```csharp
using System.Text.Json;
using Cratis.Arc.Mcp;
using Microsoft.Extensions.DependencyInjection;

public class DeliveryTools : IMcpToolSource
{
    public IEnumerable<McpToolDescriptor> Describe() =>
    [
        McpToolDescriptor.Custom("count_deliveries", "Counts deliveries per status.", ["dispatch:read"], McpToolAccess.Read) with
        {
            Title = "Count deliveries",
            OutputSchema = """{"type":"object","properties":{"count":{"type":"integer"}}}""",
            AlternativeScopes = [["fleet:read", "fleet:report"]]
        }
    ];

    public async ValueTask<McpToolResult> Invoke(McpToolInvocation invocation)
    {
        var statistics = invocation.Services.GetRequiredService<IDeliveryStatistics>();
        var count = await statistics.Count(invocation.Caller.Tenant, invocation.CancellationToken);
        var json = JsonSerializer.Serialize(new { count });
        return McpToolResult.Success(json) with
        {
            StructuredContent = JsonDocument.Parse(json).RootElement.Clone(),
            ResourceLinks = [new McpResourceLink("https://dispatch.example.test/deliveries", "Deliveries") { MimeType = "text/html" }]
        };
    }
}
```

```csharp
arc.WithMcp(mcp => mcp.AddToolSource<DeliveryTools>());
```

- A source is registered as a singleton. Resolve request-scoped services from `invocation.Services`.
- `McpToolDescriptor.Custom(name, description, requiredScopes, access, inputSchema, annotations)`: the input schema is a JSON Schema string and defaults to any object; annotations default to `McpToolAnnotations.ForRead` or `ForWrite` by access. Pass `new McpToolAnnotations(ReadOnly, Destructive, Idempotent, OpenWorld)` to state other hints.
- `AlternativeScopes` are ORed with the required set; every scope inside one set must be held. With `McpToolAccess.Write`, each set must contain `WriteScope` or an entry of `WriteScopes`, else startup throws `McpWriteToolLacksWriteScope`.
- `OutputSchema` must be a JSON Schema of type `object`, else startup throws `McpToolOutputSchemaInvalid`.
- `McpToolInvocation` carries `Tool`, `Caller`, `Arguments` (name to `JsonElement`), `Services`, `CancellationToken` and `Request`. Arc does not validate curated arguments against the input schema: validate them in `Invoke` and return `McpToolResult.Error(text)` for bad input.
- Take identity, tenant and scopes only from `invocation.Caller`. `Request` is the protocol request (for example for a progress token) and is null outside one; treat its `Params` as untrusted. Server-to-client requests such as sampling and elicitation are unavailable on the stateless transport.
- `McpToolResult.Success(text)` and `McpToolResult.Error(text)` build results. `StructuredContent` must be a JSON object and is required on success when `OutputSchema` is set; each `McpResourceLink(uri, name)` needs an absolute URI and a nonblank name, with optional `Title`, `Description` and `MimeType`. A result that breaks these rules, or a thrown exception, reaches the caller as a generic tool error. Keep the text a serialized copy of the structured content.

## Tool authorizers

```csharp
public class PlanAuthorizer(IPlans plans) : IMcpToolAuthorizer
{
    public async ValueTask<bool> IsAllowed(McpToolAuthorization authorization) =>
        await plans.Includes(authorization.Caller.Tenant, authorization.Tool.Name);
}
```

```csharp
arc.WithMcp(mcp => mcp.AddToolAuthorizer<PlanAuthorizer>());
```

Authorizers are scoped services. `McpToolAuthorization` carries `Tool`, `Caller`, `Services`, `CancellationToken` and `Operation` (`McpToolOperation.List` or `Call`). They run only for a caller whose scopes already satisfy the tool: on `tools/list` for each listed catalog tool, and on a call at admission and again at dispatch if admission allows it. Keep them cheap. All must return `true`. An exception thrown by `IsAllowed` counts as `false`, except an `OperationCanceledException` while the request is cancelled, which propagates with no audit record. For `List`, `false` only hides the tool; hiding does not stop a direct call. For `Call`, admission checks first: `false` refuses the request with HTTP 403 and body `{"error":"forbidden"}`, with no `WWW-Authenticate` challenge and no reason, before the MCP server reads it. If admission allows the call, the dispatcher checks again before it runs the tool; a refusal there is a tool error (`isError: true`), not a 403.

## Inspect the catalog

Resolve `McpToolCatalog` from the service provider for host diagnostics: `IsEmpty`, `Tools` (the validated `McpToolDescriptor` values) and `TryGet(name, out tool)`. Each descriptor exposes `Name`, `Description`, `Kind` (`McpToolKind.Query`, `Command` or `Custom`), `Access`, `RequiredScopes`, `AlternativeScopes`, `InputSchema`, `OutputSchema`, `Title` and `Annotations`. The catalog is the startup set, not what one caller may list.

## Refusals from host middleware

`McpRefusals` writes the same responses Arc writes; await the task and end the request. The methods only write a response and verify nothing.

```csharp
await McpRefusals.Unauthorized(httpContext, options);                        // 401 unauthorized with the bearer challenge
await McpRefusals.Forbidden(httpContext);                                    // 403 forbidden
await McpRefusals.InsufficientScope(httpContext, options, ["dispatch:write"]); // 403 insufficient_scope naming the scopes
```

Pass the host's configured `McpOptions`, never values from request headers. Add `stepUp: true` to `InsufficientScope` only for a verified OAuth caller.

## Server-registered tools

`WithMcp` registers the MCP server with a stateless HTTP transport; calling `AddMcpServer()` again returns the same server. With `ExclusiveTools` on, tools and tool handlers registered there are removed. Turn it off only when each such tool checks scopes and authorization and records its own audit: Arc lists them to every admitted caller, runs no scope, authorizer or availability check on them, writes no call audit record for them and logs a startup warning. A server tool whose name equals a catalog tool, ignoring case, throws `McpToolNameTakenByServerTool`. Prompts and resources added to the server are never filtered by Arc.

## Diagnose a tool call

When startup fails, a request is refused, a tool is missing from a caller's list, a call returns a tool error or you need to trace a call, read [Diagnose a tool call](csharp-diagnose-tool-call.md). It follows the order in which Arc checks a request and lists the call audit outcomes.

## Not supported in this SDK

- Approval-required commands as tools: keep them on their approval path.
- Streaming or live queries as tools: expose a finite query.
- A PAT issuance endpoint: write an application endpoint that calls `IPersonalAccessTokens.Issue` for a signed-in person.
- A Screenplay capability manifest (`screenplay-capability-manifest/1`) as the tool allowlist: Arc does not load one, so the catalog comes only from what the host declares: the explicit or attributed operation exposures and the registered curated tool sources. When a handoff includes a manifest, `cratis-screenplay-accept-model` (`references/capability-consumption.md`) covers validating it and matching each entry to a registered operation.
