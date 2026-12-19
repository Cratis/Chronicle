<!-- cratis-ai-managed: skills/cratis-security-review/references/review-checklist.md -->
# Security review checklist

## Contents

- Event log
- Identity and authentication
- Authorization
- Tenant isolation
- Exposure surfaces
- Input validation and injection
- Dependencies and serialization
- Secrets and configuration
- Frontend

## Event log

- Check which values the SDK records automatically and which values the application adds. Exclude secrets and personal data from causation using the SDK-specific mechanisms. Encrypt retained operational secrets on the event; store hashes or references instead of raw authentication credentials.
- Personal data uses the personal-data marker with the right subject. Encryption alone does not enroll a value in erasure; never combine the two markers, and neither marks an event-source id.
- In managed projections, including joins, check that each personal value is marked and retains its originating subject. A document can hold more than one subject. Verify that erasing one subject removes access to their values without erasing the other subject’s values. Check externally managed copies separately.
- If command input must never be retained, the kernel's causation property retention is `Omit`; history written before it is assessed separately.
- Plaintext already in the log requires redaction or an explicit risk decision, not a new marker. Re-read after the asynchronous replacement: payload and original causation values must be gone, but retained audit and routing metadata may still identify people. Check affected observer replay and downstream copies separately.
- Event-source ids that grant access to a stream are generated server-side, never accepted from an untrusted client.
- Upcasts can add fields with explicit compatibility defaults. Check that the default represents what is known or unknown, not an invented historical fact or an unearned permission; verify representative historic events on replay.
- Uniqueness is enforced by an append constraint, not a read-model pre-check, and is scoped as intended across namespaces.
- Where the SDK offers decision protection, a command that decides on read-model state is protected rather than trusting a possibly stale read.

## Identity and authentication

- Forwarded-identity header trust is off unless an ingress authenticates callers, strips and replaces identity headers, and is the only path to the application. Custom authentication handlers honor the trust switch.
- Signed v1 forwarding: check audience, keys and any configured peer check; missing, invalid, expired or replayed envelopes must not fall back to unsigned headers on that path. Account for process-local replay limits. If peer admission is required, verify every relevant listener receives a client certificate and checks the intended authority and peer identity.
- Signed v2 verified browser callers: check required peer admission, exact receiver bindings, person directory and explicit replay-store selection. For replica-wide protection, verify that atomic reservations are shared and store failure denies admission.
- On-behalf delegation: independently verify issuer, audience, service, signing keys, clock skew and replay scope. Test missing and invalid assertions and check represented identity and actor separately; the verified assertion is not product authorization.
- PAT and workload callers: test wrong receiving target, revoked credentials and missing scopes as well as a valid caller. Review PAT authority and recovery fences or the workload allowlist and pod-revocation window, as applicable; see Identity and authentication in your language reference.
- Browser identity is display state. Use the identity endpoint, not application cookie parsing. With Arc’s browser provider, clear the identity cache at logout; fallback to the display cookie is allowed only on a 404 from the identity endpoint, never on 401 or 403.
- Claims are verified before acting on identity; a client cannot assert who it is through a command property.
- Behind an authenticating proxy, the proxy decides who the caller is and the application authorizes the forwarded identity. Review the proxy's path lists: every anonymous path is the narrowest prefix with a stated reason. A caller the proxy can validate (a bearer or API token it issues or trusts) is admitted through a proxy-validated route, never an anonymous path. An anonymous path may accept a credential only when the application itself verifies it on every request, such as a signed third-party webhook or a token the application validates; then check that verification fails closed, that the caller's `Authorization` header is forwarded only on those exact paths, and that the handler trusts no forwarded identity there. For Cratis AuthProxy see `cratis-arc-authorize-request`.
- Development users and development tenancy are inactive outside Development. In a single-tenant production deployment, verify that fixed tenancy takes its ID solely from trusted deployment configuration.
- System-actor scopes are narrow, disposed, carry only the needed roles and never inherit the caller's principal; manually executed commands still have an owner.
- Generated identifiers are not secrets, authorization proofs or idempotency keys.

## Authorization

- Every exposed operation is authorized or explicitly anonymous with a stated reason; anonymous does not sit beside roles or authenticated on one declaration. An undeclared operation is open, so a missing declaration is a finding unless a fallback covers it.
- A query method's declaration replaces its read model's; check the effective rule per method.
- Authorization is declared at the boundary (declaration, policy, filter), never as a role check inside a handler.
- Host-framework authorization metadata is enforced only by the matching host; confirm the active host enforces what the code declares.
- Test the actual guest path with the host fallback enabled where supported. The positive case uses only policies that opt into guest evaluation, with no roles or authentication schemes. Test denial, a non-opted-in policy, and ordinary authentication, role and scheme gates without credentials; verify the handler never ran for rejected requests.
- The fallback for undeclared operations is intentional and distinct from any host fallback policy.
- Revocable live-query data has an emission guard; suppression withholds data, denial terminates or returns unauthorized; the guard never reads the producer's ambient principal.
- Validation at a caller-allowable severity is not used as an authorization or invariant guard.
- Verify unauthenticated and authenticated-but-denied outcomes for the actual host and transport; monitor both, not just 401 responses.

## Tenant isolation

- A tenant taken from a header, query string or subdomain is checked against the principal's membership before data is read or written. A membership denial rejects as unauthorized, not as a validation result a caller can drop with a raised allowed severity.
- A multi-tenant host refuses requests with no resolved tenant, or its membership check rejects the unset tenant deliberately.
- A membership check does no I/O on the request path when the SDK requires it to be synchronous; membership comes from trusted claims or a preloaded cache.
- Query results are scoped to the requesting tenant and user; a query able to return all-tenant data is a finding even if no caller reaches it today.
- Storage for each tenant resolves to its own namespace or database.

## Exposure surfaces

Test each surface on a non-Development host:

- Discovery catalogs and identity discovery: disabled when unused; authenticated (or roles) otherwise. Disabling the catalogs does not disable identity discovery. Hiding an operation from discovery does not protect it.
- Query health: authenticated with suitable roles; it exposes connection, subscription and user identifiers over direct HTTP and hubs.
- Event-model viewer: not explicitly enabled on deployed hosts, or protected by authorization.
- Exception details: not returned to callers.
- Live-query origins: restricted to the application's origin or an explicit allowlist when cookies authenticate the browser. An unset allowlist accepts any origin in some SDKs. The MCP endpoint's allowed origins are set separately.
- Endpoint groups and opt-in assemblies: internal groups are reachable only through the intended network path.
- MCP-exposed operations: check the admitted credential profile, resource binding, origin allowlist, read/write and per-tool scope boundaries, and safe descriptions. Keep exclusive catalog serving unless separately reviewed; see Exposure surfaces and host settings in your language reference.
- Telemetry and logs: application-added tags, log messages and exports carry no personal or secret values.

## Input validation and injection

- Every command property is validated (null, empty, range, format) before use.
- Queries against relational stores are parameterized; no string-concatenated SQL.
- No user-supplied value reaches a file path, shell command or process argument.
- No user-supplied value becomes a store key or namespace without validation.
- Response payloads carry only fields the client needs; over-fetching is an exposure surface.

## Dependencies and serialization

- No deserializer lets untrusted input choose the type to instantiate; polymorphic payloads resolve against a closed, declared set of types.
- No type, assembly or module is loaded from a name supplied by a caller.
- Added or upgraded packages have no known high-severity vulnerability; check with the ecosystem's audit command when the change touches dependencies.
- An upcaster or migration copies only the fields it declares; unexpected properties in a stored or incoming payload are not carried into the new shape.

## Secrets and configuration

- No secret in source, configuration files or specification fixtures.
- Secrets come from environment variables or a secrets manager.
- No hard-coded connection string outside test code.
- For Chronicle CLI login and subsequent requests, check effective connection settings and require server certificate validation (`SkipTlsValidation` must not be enabled). Verify the intended destination and trust chain; do not work around trust failures by skipping validation. See `cratis-chronicle-cli-operations`.
- For Chronicle clusters using MongoDB or SQL, verify Orleans silo and gateway TLS independently of the public endpoint. Configure `Clustering.TlsEnabled` and a loaded file-backed certificate; public TLS termination alone does not secure these connections. Verify peer trust and network isolation; see `cratis-chronicle-deploy-kernel`.
- Storage-driver command-body logging is off; it writes stored values, including personal data, to logs.
- An operational secret the system must retain is encrypted and not-audited, and never returned in plaintext through a read model.

## Frontend

- No user-supplied value is rendered as raw HTML.
- No token or secret in browser storage; use an `httpOnly` cookie or in-memory state.
- Command payloads carry only the required fields.
- No client-side access control that the server does not also enforce; a disabled button is not a control.
