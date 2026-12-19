<!-- cratis-ai-managed: skills/cratis-arc-invoke-command/references/python.md -->
# Python: invoke an Arc command

- **From a browser:** generate TypeScript proxies from the Python application (`cratis-arc-generate-proxies`) and call them through `@cratis/arc`.
- **From another Python process or any HTTP client:** `POST /<route_prefix>/<namespace>/<command-kebab>` with the camelCase JSON body, plus the tenant (`x-cratis-tenant-id` by default) and identity the service expects. `POST <route>/validate` runs authorization and validation only, with no `provide` or `handle`; a valid result is not a write.
- **In process (jobs, imports, tests):** `result = await arc.execute(RegisterAuthor(name="Ada"))`, or with `arc.context(principal=admin, tenant_id="acme")`. The command is encoded to its wire form and bound again, exactly like an HTTP body.

Read the result envelope, not just the status: `isSuccess`, `isValid` with `validationResults` (each has `reason`, `members` as wire paths and `severity`), `isAuthorized` with `authorizationFailureReason`, `hasExceptions`, `isRetryable` and `response`. Statuses: `200` success, `403` unauthorized or unavailable, `400` validation, `503` retryable, `500` exception; `401` with no envelope when authentication failed. A lost response is not a refusal: re-read state before resubmitting unless the command is idempotent. Send `X-Allowed-Severity: 2` only to let warnings pass; errors always block. `X-Correlation-ID` (a non-zero UUID) becomes the correlation id.
