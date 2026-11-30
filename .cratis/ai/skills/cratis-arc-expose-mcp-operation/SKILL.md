---
name: cratis-arc-expose-mcp-operation
description: Use when a developer needs to expose an authorized Arc command or a finite query as a scoped MCP tool. Not for exposing the HTTP query (use cratis-arc-expose-query).
compatibility: Requires Cratis.Arc.Mcp and Cratis.Arc.PersonalAccessTokens; the Library examples use Cratis and Cratis.Arc.MongoDB.
---
<!-- cratis-ai-managed: skills/cratis-arc-expose-mcp-operation/SKILL.md -->

# Expose an author operation as an MCP tool

Start with a finite read. Expose a write only if the verified caller is allowed to make that change without a separate approval.

## Prepare the host

Add explicit package references to the host project for `Cratis.Arc.Mcp` and `Cratis.Arc.PersonalAccessTokens`. Neither comes with `Cratis` or `Cratis.Arc`.

**Existing verified host:** extend its PAT scopes and tool catalog on the same Arc builder. Do not install a second verifier. The example below shows the resulting configuration for an Arc-only receiver. It assumes a `LibraryPersonDirectory` implementing `Cratis.Arc.Identity.Callers.ICallerPersonDirectory` that resolves verified account keys to persisted person records.

```csharp
using Cratis.Arc;
using Library.Identity;
using Cratis.Arc.Mcp;
using Cratis.Arc.PersonalAccessTokens;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://127.0.0.1:5000", "http://127.0.0.1:5002");
builder.AddCratisArc(options => options.EndpointGroups.Assign("capabilities", 5002),
    configureBuilder: arc => arc.WithCapabilities()
    .WithPersonalAccessTokens(new PatOptions("direct") { AllowedScopes = ["catalog:read", "catalog:write"] },
        callers => callers.ForResource("urn:catalog", "catalog-mcp", "development").UsePersonDirectory<LibraryPersonDirectory>())
    .WithMcp(mcp => mcp.Configure(options => options.ApplicationName = "catalog")));
var app = builder.Build();
app.UseCratisArc();
app.MapArcMcp();
await app.RunAsync();
```

`direct` is the PAT format key. `ForResource` binds the receiver to its resource URI, credential audience and deployment environment. Match all three to the token issuer. Keep the application's durable `IPatAuthority`, `IPatRecoveryEpoch` and `IPatPolicy` registrations.

**Fresh local host:** start with the [MCP quick start’s local development adapters](https://www.cratis.io/arc/backend/csharp/mcp/quick-start/#local-development-adapters). In Development only, import `Cratis.Arc.PersonalAccessTokens.Development` and call `UseDevelopmentPersonalAccessTokenAdapters()` after `WithPersonalAccessTokens(...)` to supply those three adapters in memory, not a person directory or an issuance endpoint. Issuance still needs a verified browser caller. When issuance and PAT verification share a receiver, configure signed v2 forwarding and call `AllowPersonalAccessTokenCallers()` inside the same `WithPersonalAccessTokens` delegate. Without a verified browser caller, exercise issuance in an isolated spec with a test-only verified caller and signing key. Never install the test signer or key in the application host.

For a combined Library host, merge `options.EndpointGroups.Assign("capabilities", 5002)` into the `configureArcOptions` lambda on `builder.AddCratis(...)`. Extend that call's existing `configureArcBuilder` lambda with the `.WithCapabilities().WithPersonalAccessTokens(...).WithMcp(...)` chain above. Keep the existing MongoDB and Chronicle registration. `catalog` gives queries the default `catalog:read` scope and commands `catalog:write`. The local client endpoint here is `http://127.0.0.1:5002/mcp`. Use HTTPS for remote clients.

## Add a tool

Annotate the existing authorized finite query method on its read model. If the only existing query is live, declare a finite one first (`cratis-arc-expose-query`). Preserve the operation’s authorization, including any requirement inherited from the read model; MCP scopes do not protect the HTTP query. For example, on `Author` with an authorized `ListAuthors` query, import `Cratis.Arc.Mcp` and add the attribute:

```csharp
[ExposeOverMcp("list_authors", Description = "Lists the library's authors.")]
public static IEnumerable<Author> ListAuthors(IMongoCollection<Author> collection) =>
    collection.Find(_ => true).ToList();
```

For an allowed write, import `Cratis.Arc.Mcp` in `Features/Authors/Registration/RegisterAuthor.cs` and add `[ExposeOverMcp("register_author", Description = "Registers an author in the library.")]` alongside `[Command]` on RegisterAuthor (`cratis-arc-declare-command` skill in `cratis/arc`).

Give the tool a name matching `^[a-z][a-z0-9_]{0,63}$` and a description. For an argument description on a command record parameter, use `[property: System.ComponentModel.Description("The author's display name")] string Name`.

## One-off scope check

With both tools configured and a client PAT issued for `catalog:read` only, list tools on the capabilities listener. Load `PAT` privately into the shell with tracing disabled. Pass the header through stdin rather than putting the token in curl’s process arguments.

```sh
printf 'Authorization: Bearer %s\n' "$PAT" |
  curl -fsS http://127.0.0.1:5002/mcp -H @- \
  -H 'Content-Type: application/json' -H 'Accept: application/json, text/event-stream' \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}'
```

In the result, expect `list_authors` and no `register_author`.

## When it goes off the usual path

- **An operation cannot be annotated, the tool needs custom behavior, or admission fails:** [configure custom exposure and inspect the call audit](references/custom-exposure-and-audit.md).
- **A command marked `[RequiresApproval]` is exposed:** Arc rejects the catalog at startup. Remove its MCP exposure, not the approval requirement. Keep the command on the approved application path.

## Avoid

- Do not expose `AllAuthors` returning `ISubject<T>`; a tool returns one result.
- Do not rely on hiding the tool. An insufficiently scoped caller must neither see it nor get data by calling it by name.
- Do not treat mapping `/mcp` as issuing credentials; configure verified callers and keep operation authorization in force.

## Related skills

- Declare the command (`cratis-arc-declare-command` skill in `cratis/arc`)
- [Protect the operation](../cratis-arc-authorize-request/SKILL.md)
