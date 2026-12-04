<!-- cratis-ai-managed: skills/cratis-security-review/references/arc-boundaries.md -->
# Arc security checks

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

- Leave forwarded identity off unless an authenticated ingress supplies it. In
  unsigned mode, `TrustForwardedIdentityHeaders` trusts the ingress, not the
  headers as proof. Verify the ingress strips and replaces caller-supplied
  identity headers and prevents direct backend access. Custom handlers must
  honor the trust switch and must not bypass signed-mode verification.
- For signed forwarding, check both `TrustForwardedIdentityHeaders` and
  `ForwardedIdentity.Enabled`. Verify the expected signer keys and audience and
  confirm missing, invalid, expired or replayed envelopes establish no forwarded
  identity, without falling back to unsigned headers. Replay protection is
  process-local; do not assume fleet-wide protection. If
  `ForwardedIdentity.ClientCertificate.Required` is configured, confirm every
  relevant listener requests a client certificate and Arc validates the immediate
  TLS peer against the configured CA and DNS allowlist. Missing or untrusted
  peers must not establish forwarded identity; HTTP headers are not peer proof.
- Application code must not read `.cratis-identity`. The backend derives identity
  from the authenticated principal; the JS client only falls back to the legacy
  cookie on 404, never on 401/403. Use `clearCache()` on logout. Browser identity
  remains display state, not server authorization.
- Test all discovery routes outside Development. Default access is authenticated
  there, or 404 when the host cannot authenticate. Explicit
  `RequireAuthentication=false` opens discovery in every environment;
  `Enabled=false` removes catalogs, not identity discovery. Set `Enabled=false` and `IdentityDiscovery=false` when neither surface
  is needed; `RequireAuthentication=false` is not a disable switch. `[ExcludeFromDiscovery]` hides documentation/catalogs,
  not invocation or authorization.
- Check ARC0019/0020/0021: conflicting declarations, Microsoft attributes without
  the ASP.NET integration, and schemes on the standalone host. Microsoft
  `[Authorize]` is enforced only by the ASP.NET host; policies/schemes fail closed
  on supported hosts. A method declaration **replaces** the type declaration.
  Guest access requires every policy in the declaration to opt in
  (`evaluatesAnonymous`), without roles/schemes.
  Verify guest endpoints remain reachable through HTTP with the authenticated
  fallback policy enabled. Keep an
  intentional `IFallbackAuthorizationEvaluator` baseline; it is separate from
  ASP.NET's `FallbackPolicy`.
- The embedded `/.cratis/event-model` viewer defaults to Debug **and** Development.
  Explicit `Enabled=true` overrides that default: check that deployed hosts have
  not enabled it, rather than claiming Production can never map it.
- Generated identifiers are not secrets, authorization proofs or idempotency
  keys.
- Arc telemetry records type/name/outcome metadata and correlation/tenant ids,
  not command/query/event payload values or validation/exception messages. Do not
  widen it with sensitive payloads or mistake this for a promise of no ids.
- Returned reactor commands marked `[ExecuteCommandsAsSystem]` use a narrow
  disposed system scope.
  Assert no caller principal carries into the system scope. Manually executing
  commands still needs explicit actor ownership.
- Revocable observable data needs `IGuardObservableQueryEmission`; it applies to
  plain HTTP snapshots/waits/long polls too. Suppression withholds data; denial
  terminates/returns unauthorized. Never read the producer's ambient principal.
- Query health is anonymous by default in Development and authenticated
  elsewhere. Audit its own authentication and role settings separately from
  discovery settings, including access to cross-user identifiers and connection
  metadata over direct HTTP and the hubs.
