<!-- cratis-ai-managed: skills/cratis-arc-isolate-tenant/references/python.md -->
# Python: isolate a tenant

Every command and query runs for a tenant (`Default` when nothing selects one); integrations use it: MongoDB picks the tenant's database and Chronicle its namespace.

```python
from cratis_arc import Arc, ArcOptions, TenancyOptions

arc = Arc("Library", packages=["library"], options=ArcOptions(tenancy=TenancyOptions(resolver="claim")))
```

| `resolver` | Tenant comes from |
|---|---|
| `"header"` (default) | `x-cratis-tenant-id` (`header=` renames) |
| `"query"` | `tenantId` (`query_parameter=`) |
| `"claim"` | the authenticated caller's `tenant_id` claim (`claim_type=`) |
| `"subdomain"` | the single label directly before `base_domain` (required); bare, nested or unrelated hosts fall back to the header |
| `"fixed"` / `"development"` | always `tenant_id` (default `development`) |
| a function | `(TenantRequest) -> str \| None` (`headers`, `query`, `host`, `principal`) |

- Selecting is not authorizing: a header, query value or host is chosen by the caller. Resolve from a claim your identity provider issues, or check membership in a policy (`arc.authorize_namespace("Library", policies=[member_of_tenant])`, `cratis-arc-authorize-request`).
- Handlers read `context.tenant_id` and `context.is_default_tenant` from `ArcContext`. MongoDB maps tenant `acme` to database `library+acme` (`MongoDB(database_resolver=...)`); Chronicle maps it to namespace `acme`, created on first use (`Chronicle(namespace_for_tenant=...)`).
- In process: `arc.context(tenant_id="acme")`, or `Scenario(...).in_tenant("acme")` in tests.
- Done when a request for tenant A never reads or writes tenant B's database or namespace, and a caller outside the tenant is refused.
