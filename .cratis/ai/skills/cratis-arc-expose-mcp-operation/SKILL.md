---
name: cratis-arc-expose-mcp-operation
description: Use when publishing an authorized Arc command or query as a scoped MCP tool, adding a curated tool, configuring the MCP receiver, or diagnosing why a tool is not listed, admitted or audited. Not for declaring the query itself (use cratis-arc-expose-query), gating a capability port or installing verified callers on their own (use cratis-arc-host-application), or connecting an MCP client to a development server.
---
<!-- cratis-ai-managed: skills/cratis-arc-expose-mcp-operation/SKILL.md -->

# Expose an Arc operation as an MCP tool

Arc serves an opt-in tool catalog over stateless HTTP on the capabilities port. Nothing is a tool until it is declared. A mapped tool runs the existing command or query through its hosted pipeline as the verified caller, so the operation's own authorization and validation still apply and the caller gains no new application permission. The catalog is fixed at startup; scopes, tool authorizers and availability then decide per request what each caller may list and call.

Use a finite query for a read: streaming queries are refused as tools. Use a command only for a write the caller may perform without separate approval. Keep subscriptions and approval workflows on their application paths. Arc MCP hosting is C#-only.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

## Default path: expose one read

1. Start with an authorized finite query (`cratis-arc-expose-query`). Keep its existing policy: MCP scopes do not protect other transports.
2. Add the MCP and personal access token (PAT) packages to the owning host. Bind a listener for the capabilities port, assign the capabilities endpoint group to that port and enable capability hosting. Assigning a port does not bind it, and startup fails when capability hosting is off or the group has no port.
3. Install PAT verified callers once (`cratis-arc-host-application` owns that setup): the receiver's resource, audience and environment, a person directory, and the credential authority, recovery epoch and policy adapters. Extend the existing installation rather than adding a second. Mapping MCP does not issue a PAT.
4. Enable MCP, set the application name and map the MCP endpoint. Names here are illustrative: `dispatch` derives the scopes `dispatch:read` and `dispatch:write`. Put the read scope in the PAT allowed scopes and grant only that scope to the test client. A tool scope missing from the allowed scopes only logs startup warning `5103`; no PAT can then see or call that tool.
5. Mark the query method for MCP exposure with a unique name such as `list_deliveries` and a description that tells the caller what it returns. Start the host: an invalid declaration fails startup rather than silently dropping a tool.
6. With a read PAT on the capabilities port, list tools and call the query. Check the result data, not just HTTP success. With an otherwise valid PAT lacking the scope, check that the tool is not listed and that calling it by name is refused without data. Send the credential on every request: initialization and session headers confer no authority. Never forward the caller's bearer token to another resource.

When a step fails, see Diagnose a tool call in your language reference.

## Capability catalog: declare and govern tools

- **Operation annotation** — the default. Put it on the command type or on a public query method of the read model, with a name matching `^[a-z][a-z0-9_]{0,63}$` and a nonblank description. One per target; it is not inherited. The command must have a handler.
- **Explicit command exposure** — select the command by type, with name and description, when the type cannot be annotated.
- **Explicit query exposure** — select the read model and its query method name when the method cannot be annotated. Declaring a tool name twice, by any route, fails startup.
- **Argument descriptions** — describe command properties and query parameters; each becomes the argument's description in the input schema. Arc builds the schema: undeclared arguments are refused, and a query that supports paging adds `page` and `page_size` (paging applies only when `page_size` is sent).
- **Operation results** — one JSON object, as text and as structured content: an outcome (success, authorization, validity, validation results, retryability) plus the response for a command, or data and paging for a query. Failures of the operation are tool errors, not HTTP errors.
- **Invalid arguments** — a missing, mistyped or undeclared argument returns a tool error, not a protocol error.
- **Additional required scopes** — repeat a scope requirement on the command type or its handler method, or on the read model, performer or query method. The caller must hold all of them plus the operation-kind scope.
- **Approval requirement** — a command that requires approval fails startup when exposed; remove the exposure, not the approval control.
- **Availability** — a gated operation that is unavailable to the caller is omitted from listing. An undecidable gate does not hide the tool; the call then fails with a retryable tool error.
- **Curated source** — register a source that describes and invokes custom tools only when mapping an existing operation is insufficient. Invocation receives the descriptor, admitted caller, JSON arguments, request services, cancellation and, when present, the protocol request. Take identity only from the admitted caller. A thrown exception becomes a generic tool error.
- **Custom access and scopes** — declare read or write and a nonempty required set. Optional alternative sets are ORed; all scopes within a set are required. Every set of a write tool must include a configured write scope, or startup fails.
- **Custom descriptor** — name, description, optional display title, input schema (any object by default) and optional output schema, which must describe a JSON object.
- **Annotations** — read-only, destructive, idempotent and open-world hints describe behavior, not authority. Reads default to read-only and idempotent, writes to destructive; neither is open-world.
- **Custom result** — text success or error, optionally structured content and resource links (URI and name; optional title, description and MIME type). Structured content must be a JSON object and is required on success when an output schema is declared; a link needs an absolute URI and a nonblank name. Otherwise the caller gets a generic tool failure. Arc does not validate content against the schema.
- **Tool authorizers** — request-scoped checks for decisions scopes cannot express. They run only for a caller whose scopes already satisfy the tool, distinguish list from call, and must all allow; a denial or a throw refuses. They cover catalog tools only.
- **Catalog inspection** — check emptiness, enumerate validated descriptors or look one up by exact name for host diagnostics. This is not a caller-filtered list.

## Capability catalog: configure the receiver

- **Endpoint group and gate** — MCP is served only on the capabilities port. By default the whole port is gated after routing; when the host selects individual gated endpoints, MCP adds its own endpoint to the selection.
- **Path** — change `/mcp` only for a deployment-specific route; it must start with `/`. POST exactly one JSON-RPC object per request: batch arrays and duplicate members are refused.
- **Profile** — PAT-only by default; choose OAuth-only for verified OAuth grants or combined for both. A valid credential of a kind the profile does not accept gets the same 401 as no credential. Selecting a profile does not install the credential verifier.
- **Application name** — supplies the PAT challenge realm and derives the read and write scopes when they are not set. When an exposed command or query has no scope for its kind (no name and no explicit read or write scope), startup fails.
- **Read scope** — override when every mapped query should require another named scope.
- **Write scope** — override when every mapped command should require another named scope; keep it distinct from read.
- **Additional write scopes** — other scopes that qualify a curated write. No blanks, repeats or the read scope. This grants no caller any scope.
- **Public origin** — the trusted externally visible origin: HTTPS (HTTP only for loopback), no path, query or fragment. Required for both OAuth profiles; optional for PAT-only, where it serves same-origin browser calls.
- **Allowed origins** — further trusted browser origins. A request without an Origin header is accepted; a supplied origin must be the public origin or listed, else 403.
- **Resource** — required for both OAuth profiles and must equal the public origin plus the path, without query or fragment. Discovery values are never derived from the request host.
- **Authorization servers** — for both OAuth profiles, at least one absolute issuer URL without credentials, query or fragment; HTTPS except loopback HTTP.
- **Scopes supported** — override the scopes advertised in OAuth metadata when the read scope plus configured write scopes are not the right set. Advertising is not authorization.
- **Protected-resource metadata** — clients discover the resource, authorization servers and supported scopes at `/.well-known/oauth-protected-resource<Path>`; PAT-only deliberately answers 404 there.
- **Request size** — set a positive byte limit when 1 MiB is inappropriate. An oversized body is refused before dispatch.
- **Exclusive tools** — leave catalog-only serving on. When off, tools registered directly on the server are listed to every admitted caller and called without any scope, authorizer or availability check and without a call audit record; a name collision with a catalog tool fails startup. Prompts and resources on the server are never filtered either.
- **Scope refusal** — an insufficient-scope 403 names the tool's required scopes in its challenge, plus the metadata location when an OAuth caller can step up.
- **Protocol refusals** — host middleware can emit the matching unauthorized, forbidden or insufficient-scope response instead of inventing another format. These only write a response; they verify nothing.
- **Call audit** — every call a verified caller makes to an Arc catalog tool is recorded with tool, caller identity, credential and outcome, including scope and authorizer refusals; never the credential secret, arguments or results. Requests rejected before a tool is identified leave no record. Tools registered directly on the server are outside the catalog and never recorded: give them their own audit. For outcome values see Diagnose a tool call in your language reference.
