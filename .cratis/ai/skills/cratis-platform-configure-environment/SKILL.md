---
name: cratis-platform-configure-environment
description: Use when configuring or verifying a Cratis application host's Chronicle server, event store and namespace for an environment. For first-time client registration or TLS and authentication, use cratis-chronicle-connect-application instead.
---
<!-- cratis-ai-managed: skills/cratis-platform-configure-environment/SKILL.md -->

# Bind an application to its Chronicle environment

## Contents

- How the binding works
- Default path
- Namespace resolution
- Capability catalog
- Off the default path
- Avoid

An application reaches Chronicle through three coordinates. A host that starts and responds does not prove that all three are the intended ones. This skill shows how to supply the coordinates, how to stop a host that lacks them and how to prove where a host is bound.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Names such as `warehouse`, `contoso` and `fixture-probe` below are illustrative.

## How the binding works

| Coordinate | Selects | When nothing is configured |
| --- | --- | --- |
| Connection string | The kernel to reach: one or more `host:port` addresses, or a DNS SRV name | Most SDKs quietly fall back to a local development kernel at `localhost:35000` |
| Event store | The store on that kernel, usually one per application or bounded context | Depending on the SDK, start-up fails, a name is derived from the program, or a literal default name is used |
| Namespace | A partition inside the store, usually one per tenant | `Default` |

Runtime behaviour a consumer must know:

- **Opening a handle can provision data.** With automatic provisioning or registration, first use can create a misspelled store or namespace instead of rejecting it. With deployment-owned registration, deploy the store, namespaces and artifacts before the host uses them; do not expect the host to provision them.
- **Development fallback is not a startup failure.** If the host uses the development binding, it can reach whatever runs on `localhost:35000`. Do not rely on a warning to catch this.
- **Verify the effective input.** Configuration precedence depends on the SDK and host. Check code overrides and inherited environment variables before assuming an injected connection is in use.
- **Namespace resolution follows the work's context.** A fixed strategy always selects the same partition. A request-scoped strategy selects a partition for the current caller; a job needs its own explicit context.
- **Shared fallback is not tenant isolation.** Some resolvers use `Default` on missing input, others reject it or use a configured namespace. Reject a missing or unauthorized tenant before resolving the store on tenant-only paths. Enable required tenancy where Arc offers it; a required tenant alone does not prove membership.
- **A healthy startup is not proof.** Health can be green against the wrong kernel or with automatic registration disabled. It does not check the fixture or the tenant's data.

## Default path

1. **Supply the binding from the environment.** Pass the connection string and the event store name through the deployment's secret provider as host configuration or environment variables. Where the SDK binds configuration, the settings sit in a `Cratis` → `Chronicle` section. SDKs without configuration binding take them as client options, so the application reads its own environment variables. See Configuration keys in your language reference.
   - Set the event store name explicitly in every environment, even where the SDK can derive one.
   - Keep one source per environment.
   - Never put an endpoint or a credential in the model, in checked-in settings or on a command line.
   - For local work, `cratis env` and `cratis config` manage environment values and secrets (see `cratis-environments-and-secrets`). `cratis config --requires <model-path>` lists what a model needs. It does not show the host's connection string.
2. **Choose where the namespace comes from** (see Namespace resolution). A single-tenant host keeps the fixed `Default` namespace. A multi-tenant host derives the namespace from the authenticated caller, or from Arc tenancy when Arc hosts it.
3. **Refuse to start on a missing binding** in every environment that must not use the development fallback.
   - Before you register the client, require both the effective connection string and an explicit store name.
   - Where exactly one server is allowed, parse the value and compare its host and port with the allowed pair. Reject SRV values and values with several hosts, because the client may connect to any address they list or resolve to.
   - Fail with fixed messages. Never include the value or the parser's error, because both can carry credentials.
   - This step checks the input, not where the client ended up.
4. **Prove the binding from inside the application.** Run a bounded smoke check with the intended authenticated caller or tenant context:
   - If the target must already exist, list it before opening an auto-provisioning handle, or use a non-provisioning handle where supported. Do not use a side-effecting health or registration call to discover whether the target exists.
   - Read the event store name and namespace that the application actually resolved, and compare them with independently expected values.
   - Read a **fixture**: an event source seeded only in this environment and namespace, such as `fixture-probe`. Require its known event, not merely a successful call.

   The fixture tells "connected to a Chronicle" apart from "connected to this environment". Repeat the check for each tenant that matters. A correct `Default` namespace says nothing about `contoso`.

## Namespace resolution

| Strategy | Source of the namespace | When the signal is missing | Use when |
| --- | --- | --- | --- |
| Fixed | One configured name | always the configured name | Single tenant, or one host per tenant |
| HTTP header | A request header, `x-cratis-tenant-id` unless renamed | `Default` | Only behind a trusted proxy that sets the header and strips it from callers |
| Subdomain | A tenant label in the request host (`contoso.example.com` → `contoso`); exact parsing depends on the resolver | Often `Default` or another configured source | The tenant is part of a validated, trusted host name |
| Authenticated claim | A claim on the authenticated user, `tenant_id` unless renamed | `Default` (also for anonymous users) | The identity provider issues the tenant |
| Custom resolver | An application function or type | Defined by the application | None of the built-in strategies fits |
| Explicit per call | A namespace passed when the store is obtained | Not applicable | Background jobs, startup tasks and admin tools that act for a known tenant |
| Arc tenancy | Arc's resolved tenant ID | Rejects when tenancy is required and no valid tenant is resolved; otherwise uses the host's default behavior | Arc hosts the application; see `cratis-arc-isolate-tenant` |

A caller can supply the HTTP Host value. Validate allowed hosts at ingress and accept forwarded host information only from trusted proxies. A trusted host or injected header selects a tenant; neither substitutes for authorization to use that tenant.

Any caller can set a header. Do not use header resolution unless a trusted proxy owns the header. Otherwise derive the namespace from the authenticated user. Subdomain resolution takes the first label of any host with three or more labels, so `www.example.com` becomes the namespace `www`. Serve tenant hosts only, or use a custom resolver. Per-request strategies have no request outside one, so they resolve to `Default`. Background work must name its namespace explicitly. Not every SDK offers every strategy. Your language reference lists which ones it has and what to do instead.

## Capability catalog

Binding sources:

- **Connection-string setting**: the host-configuration value or client option that selects the kernel. Always set it outside local development.
- **Named connection fallback**: a connection string an orchestrator injects under a name (`chronicle` unless renamed). The client uses it only when the section value is absent. The connection name and the configuration section path can both be changed. C# only.
- **Event store setting**: the store name, either as a configuration value or passed when the store is obtained. Set it in every environment.
- **Derived event store name**: when no name is configured, the client derives one from the program identifier or entry assembly. Do not rely on it across environments. C# only.
- **Fixed namespace setting**: the namespace a host uses when no per-request strategy applies.

Development connection:

- **Development connection value**: `localhost:35000` with the kernel's built-in development client credentials. Use it for local work only.
- **Default local value**: `localhost:35000` without credentials. Most SDKs still sign in with the development client credentials when a value carries none; your language reference says what yours sends.
- **No-authentication option**: `auth=none` in the connection string connects without any credentials. Use it only for a local kernel that runs with authentication turned off.
- **Development TLS allowance**: accepts the development kernel's self-signed certificate. Most SDKs apply it by default and skip server-certificate validation until the connection string sets `skipTlsValidation=false`, so put that in every non-local connection string. Where it is opt-in, it is a separate client option. TLS options themselves belong to `cratis-chronicle-connect-application`.

Namespace:

- **Namespace resolution strategies**: fixed, HTTP header, subdomain, authenticated claim and custom (see Namespace resolution).
- **Header name option**: renames the tenant header. Use it when the proxy uses another header.
- **Claim type option**: renames the tenant claim. Use it when the identity provider uses another claim.
- **Custom namespace resolver**: a function or type that returns the namespace for the current work. It must return a non-empty name.
- **Event store for an explicit namespace**: obtains the store in a named namespace, bypassing the resolver. Use it for background work and for per-tenant checks.
- **Default namespace constant**: the `Default` name. Compare against it to detect a request that fell through.
- **Ambiguous header rejection**: rejects conflicting or invalid header selections where provided by the resolver. Never pick a tenant from ambiguous input.

Provisioning (C# registration modes):

- **Automatic discovery and registration**: disable only when another path owns registration; disabled is not a provisioning check.
- **Inline**: ensures the store and registers discovered artifacts; use for a host that owns registration.
- **EventTypesOnly**: ensures the store and registers only event types; use when other artifacts are deployment-owned.
- **AtDeployment**: skips automatic kernel registration and provisioning; use when deployment owns them or an inspection handle must not provision.
- **Per-handle registration mode**: chooses a mode without changing the client's default; use a non-provisioning handle for inspection.

Inspection and verification:

- **Resolved event store name**: read it from the store the application obtained.
- **Resolved namespace**: read it from the store the application obtained, under the intended caller context.
- **Has events for an event source**: a cheap fixture-presence check in the resolved namespace.
- **Read an event source's events by type**: confirms the fixture's known event, not just any event.
- **List event stores on the server**: shows which stores exist. Use it to spot a misspelt store.
- **List namespaces in a store**: shows which tenants exist. Use it to spot a misspelt or unexpected tenant.
- **Parse a connection string**: exposes the host or hosts, the port and whether it is SRV, without connecting. Use it for the fail-fast host check.

Diagnostics:

- **Development-fallback warning**: logged when the development connection is used outside the Development environment. C# only.
- **Event store start-up log**: logs the event store name the client is using. Not every SDK logs it; where none does, log the resolved name yourself.
- **Header trust warning**: logged when the namespace comes from an HTTP header. C# only.
- **Health check**: opens the configured store and checks connection and registration status. It can be healthy with registration off, and a successful no-op registration does not prove deployment registered anything. C# only.
- **Readiness wait**: waits for the SDK's connection or registration milestone. Use a bounded wait to gate startup work; require the fixture before reporting the binding verified.

Credential safety:

- **Credential-safe rendering**: renders a connection string without the user, password, API key or certificate password. Some SDKs render safely by default and some do not; see your language reference before you log one.

## Off the default path

- **An orchestrator injects a local connection, but the application reaches another server.** Look for an inherited connection-string environment variable or a value set in code. Either one wins over the injected connection. Remove the override, then repeat the fixture read.
- **The orchestrator names the connection differently.** Name the orchestrator's resource so it matches the client's expected connection name, or point the client at the injected name. Do not copy the value into checked-in settings.
- **Several servers are allowed (multi-host or SRV).** The single-host start-up check does not apply. Validate that the value is present, then rely on the fixture read.
- **The namespace is resolved per request.** Run the smoke check for each intended tenant with its real signal (header, claim or trusted host) and authorization. Never count a rejection or a shared fallback as a tenant pass.
- **Work outside a request** (jobs, start-up seeding, reactors started by an operator) has no tenant signal. Obtain the store for an explicit namespace.
- **The model declares named secrets or extension settings.** Inventory them from the model with `cratis config --requires`, not from the host.
- **Stage sandbox:** use `cratis-stage-run-sandbox` for the sandbox's session binding instead of imposing the published store name on it.
- **Published Stage host:** the package's published name yields `app-<publishedName>`, stable across restarts and deploys. Set `Stage:Published:EventStore` (`Stage__Published__EventStore`) when retaining an existing store under another name.
- **Published Stage with an external kernel:** mount the Chronicle connection string and point `CRATIS_CHRONICLE_CONNECTION_STRING_FILE` to the file, not the value. A readable, nonempty mount replaces the bundled kernel; a configured invalid mount fails the published container's startup. Use an authenticated `chronicle://` connection. For a non-loopback kernel, the mounted value must itself carry non-development credentials; also configure `Stage:Published:Chronicle:ClientId` and `ClientSecret` (`ClientSecretFile` can supply the secret). Stage uses the mounted value as supplied, not with those settings substituted. Set `Stage:Published:Storage:Type` to match the external kernel's storage engine for Notes read models.
- **Operator inspection:** `cratis chronicle namespaces list -e warehouse` inspects the CLI's binding. Chronicle MCP `list_event_stores` and `list_namespaces(eventStore)` inspect the MCP server's binding. Use these to discover names, not to prove what the application reads.
- **Arc MCP verification:** an exposed Arc MCP operation proves the app binding only if it runs the app-side fixture probe under the intended verified caller and tenant. A tool listing or a successful operation unrelated to that probe proves no binding.

## Avoid

- Printing or logging a connection string, or a parser error about one, when reporting a missing or unreachable service.
- Treating a healthy start-up, a green health endpoint or an empty list as proof of the binding.
- Letting a production host fall back to the development connection.
- Resolving a tenant from a caller-controlled header or an unvalidated host.
- Resetting, replaying or seeding shared state to make a check pass.
