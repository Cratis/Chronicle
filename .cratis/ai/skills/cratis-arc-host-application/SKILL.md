---
name: cratis-arc-host-application
description: Use when creating, configuring or starting an Arc application host - choosing the bootstrap (including adding Chronicle to an existing Arc host through the `Cratis` package), setting host options, wiring authentication and identity details, serving a frontend, giving a known application exception a public failure status, stable error code and optional Retry-After instead of the default 500, gating product parts with feature availability (audiences, and audience or suspension sources that every replica shares) - and when verifying that the host serves a registered endpoint. Not for a Chronicle client's connection string, TLS or readiness (use cratis-chronicle-connect-application), protecting one operation (use cratis-arc-authorize-request), selecting a tenant (use cratis-arc-isolate-tenant) or adding services or configuration to a Stage-rendered application, whose host and settings files are generated (use cratis-stage-render-slice).
---
<!-- cratis-ai-managed: skills/cratis-arc-host-application/SKILL.md -->

# Host an Arc application

An Arc host publishes the application's declared commands and queries. It connects HTTP requests to operation metadata, request context and execution pipelines. Do not write a parallel HTTP controller for an operation the host already publishes. Names in the examples are illustrative.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Start with one operation

1. Use the SDK's normal application host. Register Arc once in the process that will receive HTTP traffic. Start with Arc alone unless the operation actually needs Chronicle.
2. Make a finite query or command known to the host using its discovery, generated adapters or explicit registration. Register the dependencies needed to execute it before starting the listener.
3. Mount or activate the HTTP integration and start the application. Use the generated route and matching client metadata. A service registration is not itself a listener.
4. Send a request with the operation's actual credentials and input. Check the returned application value, not just the status of the port. For a missing route check activation, discovery and route settings; for a denied request check authentication, tenant membership and operation policy separately. This proves routing and handling, not event delivery or storage durability.

## Host and route catalog

- **Owned listener:** let the application start and stop its HTTP listener when the process owns the address.
- **Embedded handler:** when a listener already exists, mount Arc there; include the upgrade path if serving observable queries.
- **Core services without HTTP:** use for trusted in-process work; do not expect generated routes to be reachable.
- **Combined host:** when event sourcing is required, compose Arc and the Chronicle client once rather than adding Arc a second time. For kernel setup use `cratis-chronicle-connect-application`.
- **Discovery scope:** include another artifact assembly, scan a feature directory or supply an explicit artifact set when normal discovery would miss or overexpose operations.
- **Generated metadata:** register build-time descriptors/adapters when the runtime depends on them; keep proxy generation aligned with the server.
- **Route prefix and leading segments:** set the base path for a gateway and strip redundant leading namespace segments for shorter paths.
- **Operation names:** control command-name and query-name inclusion separately when reproducing a required route contract; avoid ambiguous routes.
- **Query HTTP method:** disable the additional QUERY verb if the deployment cannot support it; do not remove the ordinary query endpoint.
- **API description:** publish a machine-readable description of the generated endpoints when other teams or tools consume the API, and choose the OpenAPI dialect they need. It describes commands and queries and is metadata to protect like introspection; display-name formatting changes explorer labels, not operation identity.
- **Plain endpoint:** map a hand-written route such as a health check beside the generated ones, where the SDK offers it; it bypasses the command and query pipelines, so state its authentication requirement explicitly.
- **Endpoint groups:** bind groups to ports and optional prefixes when operators need separate listeners; decide explicitly whether ungrouped routes may share group ports.
- **Controllers:** omit conventional controller registration on a host serving only Arc endpoints.
- **Static assets and fallback:** serve the built frontend if it ships with the backend (C#: read `references/csharp-deployment.md` when shipping both as one deployable); use a fallback entry file for browser navigation, not as proof an API route exists.
- **Static file policy:** choose the served directory, mount path, default documents and content types. Keep directory browsing off unless listing files is intentional; allow well-known resources explicitly when needed.

## Request context and access catalog

- **Correlation:** align the correlation header with ingress so callers and logs can identify the same request.
- **Authentication:** register a handler, a named scheme or a trusted native principal integration appropriate to the deployment. Verify credentials before constructing a caller.
- **Forwarded principal:** accept translated identity headers only if an authenticating ingress strips and replaces them and clients cannot reach the backend directly. Arc writes the ingress's provider value to the reserved claim `urn:cratis:arc:identity:provider`, replacing any forwarded copy and omitting it when the value is blank; look it up by that exact type and treat it as provider metadata for audit and diagnostics, not as a durable key. The language reference covers the claims Arc builds and how to read them.
- **Signed forwarding:** verify the envelope with the configured audience and keys; configure certificate trust when the deployment also authenticates the ingress by certificate.
- **Acting on behalf:** validate the delegated assertion against issuer, audience and signing keys; preserve the actor separately from the represented principal. Declarative authorization evaluates the represented principal, and the actor's roles never grant access. When a rule depends on who is acting, check the actor explicitly in a policy or authorization filter and deny when it is absent (see `cratis-arc-authorize-request`); otherwise the actor is for attribution and audit.
- **Verified callers:** install session, workload or personal-token verification only for credentials the product accepts. Development token adapters are not production storage or policy.
- **Identity details:** select an application provider for caller presentation data and application entry; details are neither credentials nor operation authorization. C# `IdentityDetails.Roles` adds roles to `/.cratis/me` for display only.
- **Cross-site requests:** when browsers authenticate with an ambient credential such as a session cookie, protect command routes against cross-site requests, and supply the CORS policy for a cross-origin frontend. Whether the host framework's protection covers Arc routes is SDK-specific; read the language reference.
- **Identity cookie transport:** configure the secure-cookie policy when TLS terminates outside the application; do not weaken production transport to make a local cookie work.
- **Identity discovery:** hide identity catalog information separately when general operation discovery should remain available.
- **Development rosters:** supply users and tenants for local tooling, never as proof of authentication or membership.
- **Named policies and filters:** register shared policies or pipeline participants at composition; use `cratis-arc-authorize-request` for operation requirements.
- **Tenant resolution and membership:** select a candidate tenant, then check the caller's access before opening tenant resources; use `cratis-arc-isolate-tenant`.
- **Availability:** install audience and suspension sources when access to a product part depends on rollout or entitlement; availability does not replace authorization. Those sources hold runtime data, not declarations: the audiences a caller holds (granted per tenant, user or system where the SDK records levels) and suspensions of a module, feature, slice or part; a suspension wins over every grant. Ask whether one part is offered for given input before showing it; the server still gates execution. Build the availability manifest file for review and contract tests and evaluate parts from it, never as the runtime decision. C#: read `references/csharp-availability.md` for registration, custom sources, suspension and running more than one replica. Declaration language: `cratis-screenplay-availability`.
- **Capabilities:** gate a dedicated endpoint group on verified caller kinds; select specific routes only when other routes on the group port should remain outside the gate.

## Operational catalog

- **Environment and exception exposure:** select the actual deployment environment; keep messages and stack traces out of production responses and diagnose via correlated logs.
- **Exception response mapping:** where the SDK offers it, map a known application failure category to a failure status, a stable public error code and an optional retry delay. The code names a category, never exception text; a mapped failure stays a failure and is always redacted. This changes only status, code and retry delay. To turn a known exception into a command validation finding or another command result, use the command exception mapper where the SDK offers one (`cratis-arc-invoke-command`, `cratis-arc-validate-command`); command mappings run first, and one that produces a validation result is not remapped.
- **Introspection:** decide whether to serve operation, structure, schema and roster catalogs. Require authentication and restrict roles where available; do not assume every host exposes them anonymously in development.
- **Event model viewer:** expose embedded models only when operators or developers need the explorer.
- **HTTP limits:** bound body, header, query and response sizes and read, write, idle and shutdown times to the deployment's request budget.
- **Execution capacity:** bound request duration, worker concurrency, queue depth and overload retry delay to avoid unbounded queued work.
- **Service lifetimes:** register each dependency for the application, for one execution (a request, direct call or live subscription) or per resolution. An application-lifetime service must not depend on a shorter-lived one. Where the SDK checks the dependency graph at build or startup, a missing registration, cycle or lifetime violation fails before a listener opens.
- **Scope lifecycle:** compose request-scoped services, transaction participants and cleanup or compensation deadlines when an operation borrows resources.
- **Validation severity:** cap the severity callers may allow, or ignore caller overrides entirely when the host owns validation policy.
- **Read protection:** configure rollout ceiling, generated-metadata requirement, startup admission and measurement sampling, scan and timeout budgets for protected decisions.
- **Observable transport:** configure allowed origins, upgrade support, keep-alives, first-result wait and connection lifetime for live queries.
- **Observable capacity:** bound connections, subscriptions, queued emissions, frame sizes and buffered bytes; budget handshake, writes and shutdown as well as steady-state work.
- **Query health and diagnostics:** enable protected health information and bounded diagnostics when operators need to distinguish overloaded subscriptions from failing handlers.
- **Serialization:** add application type metadata when the host serializer cannot represent an operation's payload; retain built-in metadata.
- **Calendar:** set the application time zone when calendar-based operations should not use UTC.
- **Storage and connection resolution:** install only the document, relational or graph adapter the application uses; configure shared or store-specific routing via `cratis-arc-connect-storage`.
- **Graph views:** add view projection support when the graph integration needs it, not for every graph connection.
- **MCP:** opt into an additional tool-facing surface only for intentionally exposed operations; use `cratis-arc-expose-mcp-operation`.
