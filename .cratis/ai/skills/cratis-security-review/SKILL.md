---
name: cratis-security-review
description: Use when auditing a Cratis application change for authentication, authorization, tenant isolation, untrusted input, secrets, personal data or exposure of the permanent event log, or before committing a diff that adds or removes a security marker or host security setting. Not for general correctness (use cratis-code-review), resource use (use cratis-performance-review), or implementing a control (use the owning skill named in the catalog).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-security-review/SKILL.md -->

# Cratis security review

## Contents

- What changes in an event-sourced review
- When to run it
- Route near misses
- How the runtime behaves
- Default review path
- Capability catalog
- Report
- What breaks
- How it is proven

## What changes in an event-sourced review

Ordinary appends do not remove earlier event content or causation. Adding protection now does not sanitize history. If plaintext reached the event sequence, assess explicit redaction and check all independently retained copies separately.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## When to run it

In an orchestrated or pull-request review, run security as the final gate. Working directly, run it before committing when a changed line **adds or removes** any of: an authorization, role, policy, anonymous, scope or approval declaration; a system-actor scope; a personal-data, subject, encrypted or not-audited marker; a tenant-resolution, tenant-membership or required-tenant setting; a forwarded-identity, discovery, query-health, event-model-viewer, exception-detail, origin, caller-severity or read-protection setting; or a secret-shaped identifier (connection string, private key, bearer, password, API key, access token). A removed marker is the change most worth a second look. Match changed lines, not whole files: every slice declares a command and an event type, and a trigger that fires on every commit gets skipped. Name matching misses a secret held in an innocuously named property, so read the command's properties too.

## Route near misses

- General correctness and maintainability: `cratis-code-review`. Scalability and resource limits: `cratis-performance-review`.
- Implementing a control: `cratis-arc-authorize-request`, `cratis-arc-isolate-tenant`, `cratis-chronicle-protect-personal-data`, `cratis-arc-host-application`, `cratis-arc-expose-mcp-operation`, `cratis-chronicle-constrain-append`, `cratis-chronicle-protect-decision`.
- Secret storage and environment configuration, including a secret passed on a `cratis` command line, a plain-text entry in a committed environment file, or a value revealed with `--show-secret`: `cratis-environments-and-secrets`.

## How the runtime behaves

- **Causation can carry command input.** Capture and exclusions depend on the SDK and on any application-supplied audit metadata; see Event log and personal data in your language reference. Subject key erasure does not remove causation property values.
- **Causation retention is a kernel setting.** `events.causationPropertyRetention` is `Retain` by default; `Omit` keeps each causation entry's type and time but writes no property values for new appends. It does not change what was already written.
- **Three markers, three lifecycles.** Personal data is encrypted under the subject's key and becomes unreadable when that key is erased. Encrypted (for non-personal operational secrets) uses a separate key that erasure never touches, scoped per subject (default), per namespace or installation-wide. Not-audited only keeps a command value out of causation; it neither encrypts nor enrolls in erasure. Personal data and encrypted on the same value is invalid; neither may mark an event-source id.
- **Undeclared means open.** An operation with no authorization declaration runs for any caller that can reach it, unless a fallback for undeclared operations or the host's default authorization says otherwise. Absence of a declaration is never a control.
- **A resolved tenant is a candidate.** Resolution selects a tenant; membership proves the caller may use it. Check explicit scopes and background calls separately rather than assuming request-time enforcement covers them.
- **Rejection depends on the boundary.** Check unauthenticated and authenticated-but-denied paths separately; verify the actual HTTP status or protocol result and that protected work did not run.
- **Exposure defaults differ by environment and SDK.** Review effective discovery, query health, exception details, event-model viewer and live-query origin settings on a non-Development host.
- **Forwarded identity is a deployment trust decision.** Unsigned headers are not proof: trust them only behind an ingress that authenticates callers, strips and replaces identity headers, and is the only path to the application. Verify the actual signed forwarding or delegation mode and its replay boundary; process-local state does not protect across replicas or restarts.
- **Caller-controlled validation severity.** A caller may send `X-Allowed-Severity` to make validation results up to a cap (Warning unless the host or a command changes it, where the SDK allows) non-blocking. A rule at an allowable severity is advice, never an authorization or invariant guard.
- **Hidden is not protected.** Excluding an operation from discovery hides it from catalogs and generated descriptions; it stays mapped and callable.

## Default review path

1. **Scope.** List the changed lines that hit a trigger above and the operations they reach.
2. **Trace each affected operation** from ingress to every durable or visible copy: authenticate the caller and resolve the tenant, check admission and validation before the handler, then inspect events and causation, read models, responses and streams, logs, and exports. Confirm the actual ordering in the host.
3. **Event log first.** Apply the event-log rows of the catalog to every value on that path.
4. **Boundaries.** Apply the identity, authorization, tenant and exposure rows, with the effective configuration of a non-Development host.
5. **Inputs, secrets, frontend and transport.** Follow [the review checklist](references/review-checklist.md) for the detailed checks.
6. **Report** in the format below. Unknown is not pass: mark an unreachable surface `indeterminate`.

## Capability catalog

Names are generic; your language reference gives each SDK's spelling or says it is not supported.

### Event log and personal data (Chronicle)

| Control | What it does — check when |
| --- | --- |
| Not-audited marker (property or concept type) | Keeps a command value out of causation. In an SDK that records command values, required on every command property holding a secret or credential. |
| Secret-name analyzer | Flags command properties whose names read as secrets but are recorded in causation. Names only — read the rest. |
| Personal-data marker (property or concept type) | Encrypts under the subject key; erasable. Any personal value on events or read models — see `cratis-chronicle-protect-personal-data`. |
| Subject selection (append or model) | Chooses whose key protects personal data. Check it identifies the person, not a shared entity. |
| Encrypted marker with scope (subject, namespace, global) | Encrypts a non-personal secret at rest under a non-erasable key. Retained operational secrets (third-party API keys, account numbers). |
| Key erasure and new-key allowance | Erasure operations for a subject. Check erasure flows and that new writes after erasure are intended. |
| Causation property retention (kernel) | `Retain` or `Omit` for new causation values. When command input must never be retained. |
| Redaction | Explicit asynchronous replacement by sequence number or event source, optionally narrowed by event type: removes stored payload, revisions, content hashes and original causation property values. The marker keeps original event type, time, correlation, `CausedBy`, and causation entry types and times; routing identifiers, tags and subject remain. Verify completion, replay of affected replayable observers, and separate cleanup of external copies. |
| Append constraints | Enforce uniqueness server-side. Uniqueness must never rest on a read-model pre-check — see `cratis-chronicle-constrain-append`. |
| Namespaces | Isolate each tenant's events and read models. Cross-tenant reads or writes must be impossible. |
| Marker-misuse analyzers (C#) | Personal-data or encrypted on an event-source id, both on one value, a reserved subject property name, a key redirection carrying personal data across subjects. |
| Decision protection (C#) | Reads the read-model state a command decides on fresh and guards it; refuses unsupported protected reads. A decision taken on a stale read can bypass an invariant — see `cratis-chronicle-protect-decision`. |

### Identity and authentication (Arc)

| Control | What it does — check when |
| --- | --- |
| Forwarded-identity header trust | Accepts unsigned `x-ms-client-principal*` headers. Only behind an isolating, credential-validating ingress. |
| Signed forwarded identity | Attests an ingress envelope. For signed v1 review audience, signer keys, local replay bounds and any peer-certificate check. For verified browser callers using signed v2, review explicit nonce storage and required peer admission (C#). |
| On-behalf delegation | Lets a service act for a user with a signed assertion; check issuer, audience, service, keys, clock skew, replay scope and product authority. Do not equate the assertion with verified-caller installation. |
| Verified callers (C#) | Bind one receiving resource, audience and environment; gate capability traffic separately from ordinary web authentication. See Identity and authentication in your language reference. |
| Personal access tokens (C#) | Accept only explicitly scoped tokens on the intended resource; review issuance, lifetime, revocation and recovery. |
| Cluster workload callers (C#) | Admit allowlisted Kubernetes service accounts on a workload-only capability endpoint; do not use workload credentials as human or tenant identity. |
| Required scopes (C#) | Require all declared scopes from a verified caller; this ceiling never grants permission and does not restrict a plain signed-in user. |
| Approval (C#) | Require an approval flow before dispatch; missing flow refuses. Do not expose approval-required commands as MCP tools. |
| Identity endpoint and browser identity | `/.cratis/me` derives identity from the authenticated principal. Browser identity is display state; application code must not read a `.cratis-identity` cookie. |
| Development identity sources | Restrict development users and development tenant resolution to Development. Fixed tenancy is valid when a single tenant is a deployment constant, independent of request input. |
| System actor | Runs server-side commands as an authenticated system principal with named roles, for reactors and background work. Check the scope is narrow and disposed and no caller principal leaks in. |

### Authorization (Arc)

| Control | What it does — check when |
| --- | --- |
| Authenticated, roles, named policy | Boundary declarations on commands and queries. Every exposed operation has one or is explicitly anonymous with a reason — see `cratis-arc-authorize-request`. |
| Authentication schemes on a declaration | Limits which configured scheme may authenticate the caller. Check the scheme exists on the active host. |
| Anonymous-evaluating policy | Evaluate guests only on policy-only declarations: every policy opts in, with no roles, schemes or standalone authentication requirement. Verify with host fallback active when applicable. |
| Anonymous marker | Opens an operation. Conflicts with roles or authenticated on the same declaration. |
| Method declaration on a query | Replaces the read model's declaration rather than adding to it. |
| Fallback for undeclared operations | A baseline for operations with no declaration. Keep it intentional. |
| Authorization command and query filters | Shared resource-aware gates. Contextual checks belong here or in a policy, never as a role `if` in a handler. |
| Observable emission guard | Re-evaluates each emission of a live query (allow, suppress, deny and terminate). Revocable data on streams, snapshots and long polls. |
| Authorization analyzers | Anonymous conflicting with roles or authenticated on one declaration; in C# also role names as string literals, host-framework authorization metadata the host does not enforce, and an authentication scheme on a host without one. Any hit in the diff is a finding. |

### Tenant isolation (Arc)

| Control | What it does — check when |
| --- | --- |
| Tenant resolution strategy | Header, query, claim, subdomain, fixed or development source. A caller-supplied tenant is a candidate, not proof — see `cratis-arc-isolate-tenant`. |
| Tenant membership | Checks the principal belongs to the resolved tenant. Required when the tenant comes from the request; a denial must reject as unauthorized, never as a validation result a caller can downgrade. |
| Required tenant | Refuses requests with no resolved tenant. Multi-tenant hosts. |

### Exposure surfaces and host settings (Arc)

| Control | What it does — check when |
| --- | --- |
| Discovery (catalogs, users, tenants, identity schema) | Enable, require authentication, roles; identity discovery may be a separate switch from the catalogs. Disable what is not needed; `require authentication = false` opens it everywhere. |
| Exclude from discovery | Hides an operation from catalogs only. Never treat it as access control. |
| Opt-in artifacts and endpoint groups (C#) | Remove an assembly's endpoints unless included; serve groups only on assigned ports. A port assignment is not a network boundary by itself. |
| Explicit-query read models (C#) | Exposes only marked query methods instead of every conventional one. When a helper method looks like a query. |
| Query health feed | Exposes connection, subscription and user identifiers. Authenticated outside Development; check roles. |
| Event-model viewer | Serves the event model. Explicit enable overrides the debug-and-Development default; can require authorization. |
| Exception details | Returns messages and stack traces to callers. Off in production. |
| Observable query origins | Which browser origins may open live-query connections. Unset means any origin in some SDKs and same-origin in others. Cookie-authenticated apps need a same-origin or allowlisted policy. |
| Caller validation severity | Host maximum, ignore switch, per-command allowance and per-command blocking floor. Never let a caller downgrade a guard. |
| MCP exposure (C#) | Select admitted credentials, bind the OAuth resource when applicable, and serve only the scoped catalog by default. See Exposure surfaces and host settings in your language reference and `cratis-arc-expose-mcp-operation`. |
| CLI certificate validation (Chronicle) | Check the effective destination validates the server certificate for both login and subsequent requests. |
| Cluster transport TLS (Chronicle) | Check silo and gateway traffic separately from client-facing TLS on clustered deployments. |
| Framework telemetry | Records types, names, ids and outcomes, not payload values. Review application-added tags and logs separately. |
| Storage command-body logging (C#) | Writes database command bodies, values included, to logs. Keep off. |

## Report

Write **Blockers**, **Suggestions**, **Dismissed (with reason)** and **Verdict**, `None` for an empty section, and a **Not examined:** line naming unreviewed surfaces, ranges and checks. Give each blocker its evidence, concrete consequence and proposed correction. Verdicts: **Changes requested** (a blocker), **Incomplete** (required evidence missing, no blocker), **Approved with suggestions**, **Approved** (required checks complete, no findings). Label each finding:

| Risk | Classification |
| --- | --- |
| **Critical** | Blocker: exploitable exposure to correct before merge |
| **Medium** | Suggestion: conditional exposure; state what makes it non-critical |
| **Low** | Suggestion: defense in depth |

A conditional exposure that must be fixed before merge is Critical, with its exploit conditions stated. A blocker needs a fix and re-review or a recorded decision by the risk owner; never downgrade it to advisory.

## What breaks

- **Policy presented as framework contract.** Which roles exist, what data is sensitive and what retention applies are the product's calls; raise them as questions for the owner.
- **Not-audited used for personal data.** The value leaves causation but is never encrypted or erasable.
- **Encrypted alone on a command secret.** The event is protected, but in an SDK that records command values the value still lands in causation.
- **No declaration read as closed.** An undeclared operation is open to every caller that reaches it.
- **The analyzer is trusted to find secrets.** It matches names; a property called `Value` holding a key passes.
- **Tested only in Development.** Discovery, health, exception and viewer defaults differ there.
- **Plaintext predates the protection.** New markers do not reach historic events, causation, backups or exports; assess them separately.
- **A missing check reported as verified.** Say `indeterminate`.

## How it is proven

Build and specifications are green before the report; each finding cites the location and evidence; the report states which surfaces were and were not examined.
