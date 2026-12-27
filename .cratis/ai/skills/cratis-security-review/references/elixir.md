<!-- cratis-ai-managed: skills/cratis-security-review/references/elixir.md -->
# Security review in Elixir

## Event log and personal data

Arc's command-to-Chronicle integration forwards Chronicle options and adds correlation and authenticated identity. When the principal carries an actor it records that actor with the represented identity; unauthenticated requests do not add an identity from the principal. The integration does not extract command fields **or** copy `Context.metadata` into append causation. Review custom audit writes and configured Chronicle options separately; keep user inputs and secrets out of audit extensions.

## Authorization and tenant isolation

- Use `authorize :authenticated`, roles, or a named `Cratis.Arc.Policy` installed through `:policies`. Use `allow_anonymous()` only deliberately. No declaration leaves the artifact open at the Arc boundary. Query-specific `query ..., authorize:` replaces the module's declaration. Unknown policy names deny.
- Use `Cratis.Arc.Filter` through the application's `:filters` for shared checks on commands and queries. `:tenancy` selects the request tenant; it does not check membership. Enforce membership before operating on a named namespace and reject unwanted default-tenant access; `nil` and `"Default"` select the default. See `cratis-arc-isolate-tenant` for tenant resolution and storage mapping.

## Identity and exposure

- `:authentication` selects handlers in order. `:trust_forwarded_identity_headers` opts into the Microsoft identity bridge and requires an authenticating ingress that strips client-supplied identity headers. `:forwarded_identity` supports signed v1/v3 with `enabled`, `audience` and `keys` (`key_id`, `secret_base64`); no unsigned fallback when signing is enabled.
- `:on_behalf_of` configures delegation with `enabled`, `issuer`, `audience`, `service`, `clock_skew` and `signing_keys` (`key_id`, `public_key_pem`). Review both signature and delegation checks. Each replay check is local to the application process; it does not give cross-node or restart protection.
- Review `:introspection`, `:event_model` and `:expose_exceptions` in `cratis-arc-host-application`. Keep identity, exceptions and headers out of unauthorized responses and sensitive logs, regardless of whether discovery is enabled.

## Not supported in this SDK

- Built-in tenant membership or a required-tenant switch: enforce both in an application gate.
- Arc verified-caller capability installers: route to the capability owner or enforce explicit credential verification and policy at the host boundary.
