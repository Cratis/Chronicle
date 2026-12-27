<!-- cratis-ai-managed: skills/cratis-arc-authorize-request/references/python.md -->
# Python: authenticate and authorize

Prerequisite: a hosted Arc application (`cratis-arc-host-application`).

## Authenticate

Authentication handlers run in order and the first that recognizes the request decides. A handler has `async def authenticate(self, request: AuthenticationRequest) -> AuthenticationResult` (`headers` with lowercase names, `cookies`, `query`, `path`, `method`) and returns `AuthenticationResult.authenticated(principal)`, `.failed(reason)` (answers `401`; the reason is not sent) or `.anonymous()` (let the next handler try). Register with `arc.add_authentication_handler(handler)`. A `Principal` has `id`, `name`, `roles`, `claims`, `is_authenticated` and `identity_provider`. Keep keys and secrets out of source.

`ForwardedIdentityHandler` reads the unsigned `x-ms-client-principal` headers. Arc trusts them only when `ArcOptions.trust_forwarded_identity_headers` is true (the default in Development only); enable it in production only behind ingress that strips them from client requests. Behind Cratis AuthProxy, prefer the signed identity: `ArcOptions(forwarded_identity=ForwardedIdentityOptions(audience=..., keys=[ForwardedIdentityKey(key_id, secret_base64=...)]))` (from `cratis_arc.forwarded_identity`) verifies AuthProxy's signature; invalid options raise `InvalidForwardedIdentityConfiguration` when the application is built.

## Authorize

```python
from cratis_arc import allow_anonymous, authorize, command, read_model, roles

@command(roles=["Admin"])
class RemoveAuthor(BaseModel): ...

@command
@authorize(same_tenant_admin)
class CloseTenant(BaseModel): ...

@read_model
@allow_anonymous
class Catalog(BaseModel): ...
```

- Nothing declared means open unless `ArcOptions.require_authentication_by_default` is true (set it in production). `roles` needs an authenticated caller holding any listed role; `authorize=policy` needs every policy to allow; `allow_anonymous` overrides the default. A query's roles merge with its read model's, and one is enough. The decorators work above or below `@command`, `@read_model` or `@query` (keep `@query` above its own `@roles`).
- Declare roles your application owns as types: `class Admin(Role): """Runs the workspace."""` (the docstring is its description; `name = "admin"` pins the claim value, `carries = (Reader, "cratis-identity:access-administrator")` and `operator_only = True` complete it) and require them with `@roles(Admin)`, which takes role types and names alike. `arc.declare_role("Support", "Helps customers")` declares one without a type. The roles and what each operation requires are at `GET /.cratis/authorization`.
- A policy is a sync or async function that asks for what it needs and returns `True`/`None` (allow), `False` (deny) or a string (deny with that reason). A policy runs before binding, so a `dict` parameter gets the raw body with wire names.
- `arc.authorize_namespace("Library.Admin", roles=["Admin"])` or `policies=[...]` covers a whole namespace and applies even to anonymous artifacts.
- A denial is `403` with `isAuthorized: false` and `authorizationFailureReason`. Enforce tenant and identity access on the server, in a policy, including observable queries: each subscription is authorized separately.
- Identity for the frontend: one `@identity_details_provider(details=UserDetails)` function answers `GET /.cratis/me`; without one it answers `404`. Pass `details=` when the return annotation is a union.
- Development helpers `arc.development_users([...])` and `arc.development_tenants([...])` are for Lens only and are not authentication.
- Done when an anonymous call answers `401` or `403`, an authorized call `200`, and a caller from another tenant is refused.
