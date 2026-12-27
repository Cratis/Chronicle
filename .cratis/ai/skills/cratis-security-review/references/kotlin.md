<!-- cratis-ai-managed: skills/cratis-security-review/references/kotlin.md -->
# Security review in Kotlin

## Event log and personal data

The Arc Chronicle integration appends a `Command` causation entry with the command's simple and full type names and the command key, when present. It carries inherited causation from Chronicle where supplied, but does not enumerate input properties. There is no command-field exclusion step here: keep secrets out of command keys and review explicitly supplied and inherited causation as well as event content.

## Authorization and tenant isolation

- Declare `@Authorize`, `@Roles` or intentionally `@AllowAnonymous` on the operation or model. Check `@Authorize`'s `policy`, `roles` and `schemes` against the actual host. In Spring Boot, register an `AuthorizationPolicy` bean by its exact policy name. For a resource check, use an `AuthorizationCommandFilter` or `AuthorizationQueryFilter`, not a principal-only policy. See `cratis-arc-authorize-request` for admission and live delivery checks.
- Review `cratis.arc.tenancy` resolver ordering, `required`, `claim-type` and `constrain-to-authenticated-claims`. The default claim constraint rejects a mismatch when an authenticated caller has nonblank membership claims; it does not require that any claims exist and does not constrain fixed/development selection. Supply a `TenantAccessEvaluator` for stricter membership and test missing claims as well as wrong claims. See `cratis-arc-isolate-tenant` and `cratis-arc-identity-and-tenancy-kotlin` for setup.

## Identity and exposure

- Enable `cratis.arc.platform-identity.enabled` only on isolated Spring MVC ingress that strips and replaces the platform headers. Supply `ArcPlatformIdentityTrust` that identifies the trusted ingress; the default denies trust.
- With an application `SecurityFilterChain`, install `ArcPlatformAuthenticationFilter` after existing authentication mechanisms and before `AnonymousAuthenticationFilter`, only in chains intended to accept platform identity. Keep `arcPlatformAuthenticationFilterRegistration` disabled so that the servlet container does not run it separately. Arc does not rewrite application chains. With no application chain, the enabled bridge supplies an authenticated-everywhere chain and retains CSRF; an Arc anonymous declaration does not bypass host admission.
- Verify trusted requests, rejected invalid submissions, ignored headers on chains without the filter, and protected/default host routes. A valid submission does not replace an already authenticated Spring identity. Preserve request-attribute security context for redispatch; do not persist bridge credentials to the session. Check effective discovery and live-query origin configuration in `cratis-arc-host-application`.

## Not supported in this SDK

- Arc verified-caller capability installers: use host credential verification or route to the capability-owning service. The platform bridge is not signature verification; review signed v2 via `cratis.arc.forwarded-identity.v2` and its `ForwardedIdentityNonceStore` bean.
