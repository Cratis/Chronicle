<!-- cratis-ai-managed: skills/cratis-arc-isolate-tenant/references/typescript.md -->
# Resolve and verify tenant scope in Node

When callers switch between tenants, keep the default header resolver and configure `tenancy: { required: true, membershipClaim: 'memberships' }`. The `x-cratis-tenant-id` request header selects the tenant. Supply the authenticated principal through the host, with a comma-separated `memberships` string from the identity provider, not the request body.

On this tenant-only host, call both a command and a query as an authenticated caller. Omit the header (400), then select a valid tenant with no membership claim and with a nonmatching claim (403 in both cases). Assert zero handler calls and zero storage accesses for each refusal. Then call as a member; use the handler’s tenant context for storage rather than reading the header again. Membership is not checked for an absent selection: on a mixed host, explicitly refuse absence before a tenant-only operation.

Use a verified claim instead of the header when the identity provider assigns the tenant and callers cannot switch it. For claim-based selection, custom resolution and storage defaults, use the `cratis-arc-tenancy-typescript` skill (installed with `cratis/arc/server-typescript`).
