<!-- cratis-ai-managed: skills/cratis-security-review/references/typescript.md -->
# Security review in TypeScript

## Event log and personal data

The Arc Chronicle integration records the command name and captures own enumerable string-keyed fields as `Value.<field>` only when the value is a string, number, boolean, bigint, `Guid`, `Date`, `DateOnly`, `TimeOnly` or `TimeSpan`, including supported values unwrapped from `ConceptAs`. It uses ISO formatting for `Date` and cuts rendered values at 1,024 JavaScript string code units. It does not serialize arbitrary objects or arrays.

A personal-data-marked command type skips field capture. Individual fields are skipped for `@notAudited()`, property PII metadata, PII metadata on an object value's type, reserved names (`__proto__`, `constructor`, `prototype`), or case-insensitive name matches for `password`, `secret`, `token`, `credential` or `apiKey`. Add `@notAudited()` explicitly if a sensitive field is not covered; these name matches are not a general secret detector. Review manually supplied causation separately.

## Authorization and tenant isolation

- Declare `@authorize`, `@roles` or intentionally `@allowAnonymous`; register policies with `addAuthorizationPolicy`. For resource checks use a scoped policy class or command/query authorization filters. Inspect effective query metadata, not just the containing read model. See `cratis-arc-authorize-request` for operation declarations, per-emission checks and policy registration.
- Configure `tenancy.required` when an unset tenant must be rejected. `tenancy.membershipClaim` requires a matching tenant in the selected principal's own comma-separated string claim for built-in resolution. A custom `tenancy.resolve` returns a trusted result directly; enforce membership and missing-tenant behavior in that resolver or another mandatory gate. Verify both denials on a real request and on live delivery as applicable.

## Identity and exposure

- Use configured `authentication` or `authenticationSchemes` with host-verifiable credentials. Register `microsoftIdentityPlatform()` only behind an isolating ingress that strips and replaces forwarded headers; registration opts into trust and does not verify a signature.
- Where the Arc browser `IdentityProvider` is used, call `IdentityProvider.clearCache()` at logout. Cookie fallback is only on `/.cratis/me` returning 404, never 401 or 403. Do not use browser cache state as authentication.
- `query.allowedOrigins` can be an exact origin allowlist or a predicate. Without an override the browser origin is checked against host metadata (not forwarded headers); absence of an origin is not an authentication decision. Review introspection, generated APIs and exception exposure in `cratis-arc-host-application`.

## Not supported in this SDK

- Arc verified-caller capability installers: verify credentials and receiving-resource bindings in the host or route to the service owning the capability. Keep tenant and product policy checks separate.
