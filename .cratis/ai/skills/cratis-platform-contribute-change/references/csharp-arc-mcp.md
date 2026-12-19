<!-- cratis-ai-managed: skills/cratis-platform-contribute-change/references/csharp-arc-mcp.md -->
# Contribute to Arc MCP hosting

## Default path

Exercise the Arc MCP spec host with a deliberately exposed operation. `WithMcp` installs stateless HTTP serving in an Arc host configured with `WithCapabilities`, a port assigned to the `capabilities` group and a verified-caller installation. Assigning a port does not bind a listener: bind the capability listener and restrict it to trusted ingress. `UseCratisArc` activates the Arc pipeline; `MapArcMcp` maps tools and protected-resource metadata.

For example, expose a shipment-status query with a read scope. Use an accepted credential to prove that it is listed and callable. Repeat without its scope: it must not be listed and a direct call is denied. Also prove that the operation's own authorization still governs an otherwise admitted call. If it is reachable on the default listener or without a verified caller, fix routing or admission before changing the catalog.

## Exposure and extension points

| Surface | What it does and when to use it |
| --- | --- |
| `WithMcp` | Adds the MCP package to Arc's builder; pass a configuration callback only to declare tools, options or extensions in code. |
| `MapArcMcp` | Maps the MCP and metadata endpoints; `MapCratisArcMcp` is a deprecated spelling of this endpoint mapping. |
| `ExposeOverMcp(name)` and `Description` | Opt in a command class or query method with a stable explicit snake-case name and required nonblank description. |
| `Expose<TCommand>(name, description)` | Registers a write tool from host code when the command does not own its MCP declaration. |
| `ExposeQuery<TReadModel>(method, name, description)` | Registers a read tool from host code; select the query with `nameof`. The fully qualified string overload is deprecated. |
| `Description` on a command property or query parameter | Supplies the argument description for the generated input schema. |
| `RequiresScope` | Adds required scopes to the read or write scope; repeat to require all extras. Write scope does not imply read scope. |
| `RequiresApproval` | Makes a command ineligible for MCP; keep the approved flow on its owning interface. |
| `Configure` | Sets `McpOptions` on the host. |
| `AddToolSource<TSource>` | Registers an `IMcpToolSource`: use `Describe` for curated descriptors and `Invoke` to handle calls that are not plain Arc commands or queries. |
| `AddToolAuthorizer<TAuthorizer>` | Registers a scoped `IMcpToolAuthorizer`; `IsAllowed` narrows access through `McpToolAuthorization.Operation` (`List` or `Call`) and never grants missing scopes. |
| `McpToolCatalog.Tools`, `IsEmpty`, `TryGet` | Inspect the validated catalog, not per-caller visibility; runtime listing still evaluates access. |

## Options

| `McpOptions` member | What it does and when to set it |
| --- | --- |
| `Path` | Overrides the MCP path; must start with `/`. |
| `Profile` | Limits accepted credentials: use `PatOnly` for PATs, `OAuthOnly` for OAuth grants or `Combined` when both are verified. A browser-session credential is not accepted. |
| `ApplicationName` | Supplies the scope prefix and PAT challenge realm when configuring an application. |
| `ReadScope` | Overrides the derived application read scope required by query tools. |
| `WriteScope` | Overrides the derived application write scope required by command tools. |
| `WriteScopes` | Adds valid write scopes for curated tools; no blanks, duplicates or read-scope entries. |
| `ScopesSupported` | Sets advertised scopes for metadata when the normal read and write scope list is insufficient. It does not grant scopes. |
| `PublicOrigin` | Configures the trusted public origin, never inferred from the request host; required with OAuth. |
| `Resource` | Sets the canonical resource URI for OAuth; it must equal the public origin plus the configured path. |
| `AuthorizationServers` | Sets the trusted issuer URLs advertised by OAuth metadata; OAuth requires at least one. |
| `AllowedOrigins` | Adds explicitly trusted browser origins beyond the public origin. Requests without `Origin` are allowed through this check. |
| `MaxRequestBodySize` | Changes the positive byte limit enforced before reading the request as an MCP call. |
| `ExclusiveTools` | Keep the catalog-only default. Disabling it also serves directly registered MCP server tools, which need their own authorization; overlapping names fail startup. |

Use `ArcOptions.EndpointGroups.Assign` to select the capabilities port. Keep the normal port-wide capability gate unless a host intentionally needs `CapabilitiesOptions.GatedEndpoints` to select particular routes; MCP is gated in either case, and protected-resource metadata is exempt. Configure `WithPersonalAccessTokens` or `WithVerifiedCallers` for the credential kinds served. Token issuance belongs to the host's authority, not the MCP endpoint. For PAT installation:

- `PatOptions.ResourceKey` selects the product resource (`direct`, `studio` or `stage-<app>`).
- `AllowedScopes` selects the exact token scopes; include the scopes needed by the MCP tools. Wildcards and administrative or approval scopes are unsupported.
- `MaximumLifetime` lets the host lower the issuance and verification ceiling below ninety days.
- `ReservedLegacyPrefixes` refuses additional retired ASCII credential namespaces; include the trailing underscore.

## Admission and results

- A request on the normal listener is not served. On the capability listener, an untrusted origin is denied, an absent or unaccepted credential gets a 401 challenge, an admitted non-POST request gets 405, an oversized body gets 413 and invalid JSON, duplicate members or a batch request get 400. The metadata GET advertises OAuth configuration for OAuth profiles and returns 404 under PAT-only hosting.
- Every request needs its own verified credential and current policy. `Mcp-Session-Id` cannot restore authority; the stateless transport neither issues nor accepts one. A tool uses the admitted caller, not a bearer token to forward downstream.
- `tools/list` filters the catalog by each tool's scopes, list authorizers and operation availability. `tools/call` checks scopes (403 `insufficient_scope`) and authorizers (403 `forbidden`) before dispatch. Denying visibility does not authorize or deny execution by itself. Every authorizer must allow the checked operation; an exception fails closed. The dispatcher checks again, then the normal Arc operation still applies its own authorization and validation.
- Command/query tools return matching JSON as text and structured content, with `outcome` and command `response` or query `data` and `paging`. A failed operation sets the tool error flag; this differs from HTTP admission refusal. Query arguments are scalar or collection arrays; paging needs `page_size`, with optional `page`. Streaming query results are not available here; use the query's streaming interface instead.
- `McpRefusals.Unauthorized`, `Forbidden` and `InsufficientScope` let host middleware write the same refusals, not verify credentials. Use `stepUp` only for verified OAuth callers supporting it. Do not leak tool exceptions, credentials or tenant data in diagnostics.

## Curated tools and server-owned content

- `McpToolDescriptor.Custom` declares name, description, required scopes, `Read` or `Write` access and optional input schema and annotations. Use `Title` for display and `OutputSchema` for an object result schema; declared output schemas require structured content on success. Keep `ReadOnly`, `Destructive`, `Idempotent` and `OpenWorld` annotations truthful, not as authorization controls.
- `AlternativeScopes` accepts any complete alternative set or the complete primary `RequiredScopes` set. Every set is nonempty; every declared set for a write tool must contain a configured write scope. Test both allowed and denied scope sets against list and call.
- `McpToolInvocation` provides the tool, verified `Caller`, arguments, request services and cancellation token. Use optional `Request` only for protocol features such as progress; never derive authority from it. Stateless serving does not support server-to-client requests such as sampling or elicitation.
- `McpToolResult.Success` and `Error` return text. With `StructuredContent`, make text a serialized copy of the object. Arc checks that the content is an object but does not validate it against the declared schema; test schema conformance yourself. `ResourceLinks` adds links after the text: a `McpResourceLink` needs an absolute `Uri` and `Name`, with optional `Title`, `Description` and `MimeType`.
- Prefer catalog tools. When hosting directly registered server tools outside it, implement tool-level authorization yourself; endpoint admission alone does not enforce catalog scope and authorizer rules on those tools. Prompts and resources are not catalog-filtered either, so enforce their access separately or leave them unregistered.
